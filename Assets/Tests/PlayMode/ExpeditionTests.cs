using System.Linq;
using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class ExpeditionTests : MainSceneFixture
    {
        Vector3 Feet => Game.Rig.transform.position;
        static Vector3 Flat(Vector3 p) => new(p.x, 0, p.z);

        // Drive the real controller at 60 Hz. Keep AI stationary while measuring
        // clearance and advance the monster clock separately for boss attacks.
        void Walk(Vector3 destination)
        {
            Game.Rig.SetLook(0, 0);
            int budget = 100 + Mathf.CeilToInt(Vector3.Distance(destination, Feet) * 15);
            for (int frame = 0; frame < budget; ++frame)
            {
                var delta = Flat(destination - Feet);
                if (delta.magnitude < .19f)
                {
                    Assert.That(Feet.y, Is.EqualTo(destination.y).Within(.45f), $"Elevation at {destination}");
                    return;
                }
                var direction = delta.normalized;
                Game.Rig.Motor.Step(new Vector2(direction.x, direction.z), false, false, false, 1f / 60);
            }
            Assert.Fail($"{Hero.Act} floor {Hero.Floor} blocked at {Feet} walking to {destination}");
        }

        void Shoot(MonsterActor actor)
        {
            if (Game.Combat.Frozen) Game.Combat.Tick(Game.Combat.StatusTime(Ailment.Freeze) + .01f);
            if (Hero.Life < Game.Combat.MaxLife * .65f) Game.Combat.UseFlask(FlaskId.Crimson);
            Assert.IsTrue(Game.Combat.IsAlive, $"Killed fighting {actor.DisplayName} phase {actor.Phase}");
            Cast(actor.transform.position + Vector3.up * (actor.Height * .5f));
            Game.Combat.Tick(.8f);
        }

        void Hunt(MonsterActor actor)
        {
            for (int i = 0; i < 100 && actor.IsAlive; ++i) Shoot(actor);
            Assert.IsFalse(actor.IsAlive, $"Could not defeat {actor.DisplayName} at {actor.transform.position} from {Feet}");
        }

        void CrossFloor()
        {
            var rooms = Game.Layout.Rooms;
            for (int i = 1; i <= 4; i++)
            {
                var center = rooms[i].Center;
                var link = Game.Layout.Connections[i - 1];
                Walk(link.Start);
                Walk(link.End);
                // Clear monsters standing in the middle of north/south lanes.
                foreach (var actor in Game.Monsters.Monsters)
                {
                    var offset = actor.transform.position - center;
                    if (actor.IsAlive && Mathf.Abs(offset.x) < 1 && Mathf.Abs(offset.z) < 6)
                        Hunt(actor);
                }
                Walk(center);
            }
            var last = Game.Layout.Connections[4];
            if (Hero.Floor == 2)
            {
                Assert.IsFalse(Game.World.GateOpen);
                var gate = Game.World.Objects.Single(o => o.Kind == WorldObjectKind.BossGate);
                Assert.IsFalse(Game.World.Objects.Single(o => o.Kind == WorldObjectKind.Exit).Available);
                Walk(last.Start);
                var dir = (last.End - last.Start).normalized;
                for (int i = 0; i < 120; ++i)
                    Game.Rig.Motor.Step(new Vector2(dir.x, dir.z), false, false, false, 1f / 60);
                Assert.That(Vector3.Dot(gate.transform.position - Feet, dir), Is.InRange(.3f, 1f));
                Walk(rooms[4].Center);
                Hunt(Game.Monsters.Monsters.Single(m => m.Data.Rank == MonsterRank.Rare));
                Assert.IsTrue(Game.World.GateOpen);
                Assert.IsFalse(gate.Available);
            }
            Walk(last.Start);
            Walk(last.End);
            if (Hero.Floor == 2) return;

            var hall = rooms[5].Center;
            foreach (var actor in Game.Monsters.Monsters)
                if (actor.IsAlive && Vector3.Distance(actor.transform.position, hall) < 6)
                    Hunt(actor);
            Walk(hall);
            Walk(Game.Layout.Exit + Vector3.back * 2.3f);
            Use(WorldObjectKind.Exit, false);
        }

        void FightBoss(BossId expected)
        {
            var boss = Game.Monsters.Monsters.Single(m => m.IsBoss);
            Assert.AreEqual(expected, boss.Data.Boss);
            int drops = Game.World.Loot.Count;
            for (int phase = 1; phase <= 3; phase++)
            {
                Assert.AreEqual(phase, boss.Phase);
                var previous = Game.Monsters.Hazards.ToArray();
                bool attacked = false;
                for (int tick = 0; tick < 100 && !attacked; ++tick)
                {
                    Game.Monsters.Step(.05f);
                    Physics.SyncTransforms();
                    attacked = Game.Monsters.Hazards.Any(h => h.Caster == boss && !previous.Contains(h));
                }
                Assert.IsTrue(attacked, $"{expected} phase {phase} never attacked");
                for (int i = 0; i < 150 && boss.IsAlive && boss.Phase == phase; i++) Shoot(boss);
            }
            Assert.IsFalse(boss.IsAlive);
            Assert.AreEqual(GameState.Victory, Game.State);
            Assert.Contains(expected, Hero.DefeatedBosses);
            Assert.IsTrue(Game.World.Objects.Single(o => o.Kind == WorldObjectKind.Exit).Available);
            Assert.IsTrue(Game.ContinueVictory());
            var rewards = Game.World.Loot.Skip(drops)
                .OrderByDescending(l => l.Star).ThenByDescending(l => l.Item.Rarity).ToArray();
            Assert.GreaterOrEqual(rewards.Length, 4);
            if (expected == BossId.AstralRiftGuardian) Assert.IsTrue(rewards[0].Star);
            foreach (var loot in Game.World.Loot) loot.Land();
            // Surviving summons can obstruct the line of sight from one side.
            var prize = rewards[0].Interaction;
            for (int angle = 0; angle < 360; angle += 45)
            {
                Game.Rig.Motor.Teleport(prize.transform.position + Quaternion.Euler(0, angle, 0) * Vector3.back * 2.3f);
                Look(prize.LabelPosition);
                if (Game.World.Focus(Eye) == prize) break;
            }
            Use(prize, false);
            Assert.Contains(rewards[0].Item, Hero.Inventory);
            Use(WorldObjectKind.Exit);
            Assert.AreEqual(GameState.Sanctuary, Game.State);
        }

        [Test]
        public void StarterFireballsBeatFirstChampionUnderLiveAttack()
        {
            StartHero(Class.Spellweaver);
            Assert.IsTrue(Game.Travel(ActId.SunkenCatacombs));
            var target = Game.Monsters.Monsters.First(m => m.Data.Rank == MonsterRank.Champion);
            Walk(Game.Layout.Connections[0].End);
            int attacks = 0, threats = 0;
            Game.Events.Subscribe<ThreatIndicatorEvent>(e => threats++);
            for (int tick = 0; tick < 300 && target.IsAlive && Game.Combat.IsAlive; tick++)
            {
                Look(target.transform.position + Vector3.up * (target.Height * .5f));
                // Give the pack the first attack so triple fireballs cannot preempt all telegraphs.
                if (threats > 0 && Game.Combat.TryCast(SkillSlot.LMB, Eye.position, Eye.forward)) attacks++;
                Game.Combat.Tick(.05f);
                Game.Monsters.Step(.05f);
            }
            Assert.IsTrue(Game.Combat.IsAlive);
            Assert.IsFalse(target.IsAlive);
            Assert.Greater(threats, 0);
            Assert.Greater(attacks, 0);
            Assert.Greater(Hero.Gold, 100);
            Assert.IsNotEmpty(Game.World.Loot);
        }

        [Test]
        public void SecretWallOpensToAReachableChest()
        {
            StartHero(Class.Shadowblade);
            Assert.IsTrue(Game.Travel(ActId.SunkenCatacombs));
            var link = Game.Layout.Connections.Single(l => l.Type == ConnectionType.SecretWall);
            var wall = Game.World.Targets.Single(t => t.Kind == TargetKind.SecretWall);
            var direction = (link.End - link.Start).normalized;
            Game.Rig.Motor.Teleport(link.Start);
            for (int i = 0; i < 4 && wall.IsAlive; i++)
            {
                Cast(wall.transform.position + Vector3.up * 1.5f);
                Game.Combat.Tick(.6f);
            }
            Assert.IsFalse(wall.IsAlive);
            var center = Game.Layout.Rooms[link.To].Center;
            Walk(center - direction * 2.4f);
            Use(Game.World.Objects.Single(o => o.Kind == WorldObjectKind.Chest && o.transform.position == center), false);
            Assert.IsNotEmpty(Game.World.Loot);
        }

        void CraftAndOpen(int tier)
        {
            StartHero(Class.Shadowblade);
            Use(WorldObjectKind.MapDevice);
            Assert.IsFalse(Game.OpenRift(0));
            Game.ShowPanel(PanelId.None);
            // The campaign test earns this unlock. Isolate device tests with
            // a post-Ignaroth character and exactly one recipe of materials.
            ProgressionService.DefeatBoss(Hero, BossId.Ignaroth);
            Equip(new ItemGenerator(99).Generate(50, Rarity.Common, Slot.MainHand));
            Hero.Scrap = tier * 3;
            Hero.ArcaneDust = tier;
            Hero.VeiledCrystals = tier - 1;
            Use(WorldObjectKind.MapDevice);
            Game.Actions.CraftWaystone(tier);
            Assert.AreEqual(2, Hero.Waystones.Count);
            Assert.Zero(Hero.Scrap + Hero.ArcaneDust + Hero.VeiledCrystals);
            var original = Hero.Waystones[1];
            Assert.AreEqual(tier, original.Tier);
            Game.Actions.RerollWaystone(1);
            var rolled = Hero.Waystones[1];
            Assert.AreNotEqual(original.Seed, rolled.Seed);
            Assert.Zero(Hero.Currency[(int)CurrencyOrbId.Chaos]);
            Assert.IsTrue(Game.OpenRift(1));
            Assert.AreEqual(GameState.Rift, Game.State);
            Assert.AreEqual(tier, Game.Layout.Waystone.Tier);
            Assert.AreEqual(rolled.Seed, Game.Layout.Seed);
            Assert.GreaterOrEqual(rolled.Modifiers.Count, 1 + (tier - 1) / 5);
            Assert.AreEqual(1, Hero.Waystones.Single().Tier);
            Assert.Zero(Game.World.RiftProgress);
            Assert.IsFalse(Game.World.GateOpen);
        }

        [TestCase(4)]
        [TestCase(15)]
        public void CraftedRiftRequiresKillsAndRewardsNextTierUpToCap(int tier)
        {
            CraftAndOpen(tier);
            float progress = 0;
            foreach (var enemy in Game.Monsters.Monsters.ToArray())
            {
                if (!enemy.IsAlive || enemy.Data.Archetype == MonsterArchetype.TreasureGoblin) continue;
                Assert.IsFalse(Game.Monsters.Monsters.Any(m => m.IsBoss));
                Game.Rig.Motor.Teleport(enemy.transform.position + Vector3.back * 2);
                Hunt(enemy);
                Assert.Greater(Game.World.RiftProgress, progress);
                progress = Game.World.RiftProgress;
                if (Game.World.GateOpen) break;
                Assert.Less(progress, 1);
            }
            Assert.AreEqual(1, progress);
            Assert.IsTrue(Game.World.GateOpen);
            Game.Rig.Motor.Teleport(Game.Layout.BossSpawn + Vector3.back * 9);
            FightBoss(BossId.AstralRiftGuardian);
            Assert.AreEqual(Mathf.Min(15, tier + 1), Hero.Waystones[1].Tier);
            var id = Hero.Inventory.Last().Id;
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Continue(0));
            Assert.AreEqual(id, Hero.Inventory.Last().Id);
            Assert.AreEqual(2, Hero.Waystones.Count);
        }

        [Test]
        public void AbandoningRiftConsumesStoneAndLoadsSanctuary()
        {
            CraftAndOpen(8);
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Continue(0));
            Assert.AreEqual(GameState.Sanctuary, Game.State);
            Assert.AreEqual(1, Hero.Waystones.Single().Tier);
            Assert.IsNull(Game.Layout.Waystone);
        }

        [TestCase(701)]
        [TestCase(-2026)]
        public void WalkAllSixFloorsBreakSealsAndWinThreeActs(int seed)
        {
            StartHero(Class.Shadowblade, seed: seed);
            Assert.IsFalse(Game.Travel(ActId.FrostspireBastion));
            for (int act = 1; act <= 3; act++)
            {
                Assert.IsTrue(Game.Travel((ActId)act));
                Assert.AreEqual(1, Hero.Floor);
                CrossFloor();
                Assert.AreEqual(2, Hero.Floor);
                Assert.AreEqual((ActId)act, Hero.Act);
                Assert.IsTrue(Game.ReturnToTitle());
                Assert.IsTrue(Game.Continue(0));
                Assert.AreEqual(2, Hero.Floor);
                Assert.AreEqual((ActId)act, Hero.Act);
                CrossFloor();
                FightBoss((BossId)(act - 1));
                Assert.Contains((ActId)(act + 1), Hero.Waypoints);
            }
            Assert.AreEqual(1, Hero.Waystones.Single().Tier);
            Assert.Greater(Hero.Level, 1);
        }
    }
}
