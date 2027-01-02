using System.Collections.Generic;
using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public class MonsterEncounterTests
    {
        sealed class Hero : IDamageable
        {
            public Transform Transform { get; set; }
            public Faction Faction => Faction.Player;
            public bool IsAlive => Life > 0;
            public float Life { get; private set; } = 10000;
            public float MaxLife => 10000;
            public HitResult TakeDamage(CombatHitInfo hit)
            {
                Life -= hit.Damage;
                return new HitResult { DamageDealt = hit.Damage };
            }
        }

        Hero player;
        GameEventBus bus;
        MonsterDirector ai;
        DungeonLayoutData layout;

        [SetUp]
        public void SetUp()
        {
            player = new Hero { Transform = new GameObject("Target").transform };
            ai = new GameObject("Encounter").AddComponent<MonsterDirector>();
            layout = new DungeonLayoutData { Act = ActId.SunkenCatacombs, Seed = 37 };
            bus = new GameEventBus();
            ai.Initialize(layout, player, bus);
        }

        [TearDown]
        public void TearDown()
        {
            ai.Clear();
            Object.DestroyImmediate(ai.gameObject);
            Object.DestroyImmediate(player.Transform.gameObject);
        }

        MonsterActor Spawn(MonsterArchetype type, float distance, params EliteAffix[] affixes)
            => ai.Spawn(new MonsterSpawnData
            {
                Archetype = type, Position = Vector3.forward * distance,
                Rank = affixes.Length == 0 ? MonsterRank.Normal : MonsterRank.Rare,
                Affixes = new List<EliteAffix>(affixes)
            });

        CombatHitInfo Hit(float amount, Ailment? ailment = null, float seconds = 2) => new()
        {
            Source = player.Transform.gameObject, Faction = Faction.Player, Damage = amount,
            Ailment = ailment, AilmentDuration = seconds, Direction = Vector3.forward
        };

        [Test]
        public void RampToUpperRoomHonorsGateAndElevation()
        {
            layout.Rooms.Add(new RoomData { Center = Vector3.zero, Size = Vector3.one * 10 });
            layout.Rooms.Add(new RoomData { Center = new Vector3(0, 4, 20), Size = Vector3.one * 10 });
            layout.Rooms.Add(new RoomData { Center = new Vector3(20, 4, 20), Size = Vector3.one * 10 });
            layout.Connections.Add(new RoomConnection { From = 0, To = 1, Type = ConnectionType.Stairs,
                Start = new Vector3(0, 0, 5), End = new Vector3(0, 4, 15) });
            layout.Connections.Add(new RoomConnection { From = 1, To = 2, Type = ConnectionType.BossGate,
                Start = new Vector3(5, 4, 20), End = new Vector3(15, 4, 20) });
            ai.Initialize(layout, player, bus);
            var nav = ai.Navigator;
            Vector3 goal = layout.Rooms[2].Center;
            Assert.AreEqual(2, nav.Project(new Vector3(0, 0, 10)).y, .001);
            Assert.AreEqual(layout.Connections[0].Start, nav.Waypoint(Vector3.zero, goal));
            nav.CanTraverse = edge => edge.Type != ConnectionType.BossGate;
            Assert.AreEqual(Vector3.zero, nav.Waypoint(Vector3.zero, goal));
            nav.CanTraverse = null;
            player.Transform.position = goal;
            var actor = Spawn(MonsterArchetype.Swarmer, 0);
            actor.Engage();
            ai.Step(12);
            Assert.Less(Vector3.Distance(actor.transform.position, goal), 2);
        }

        [TestCase(MonsterArchetype.Swarmer, 1.2f)]
        [TestCase(MonsterArchetype.Archer, 12)]
        [TestCase(MonsterArchetype.Summoner, 9)]
        [TestCase(MonsterArchetype.Hound, 6)]
        [TestCase(MonsterArchetype.ShieldKnight, 1.5f)]
        [TestCase(MonsterArchetype.Wisp, 7)]
        [TestCase(MonsterArchetype.Bomber, 1.5f)]
        [TestCase(MonsterArchetype.Golem, 3)]
        [TestCase(MonsterArchetype.BeamCultist, 9)]
        [TestCase(MonsterArchetype.Gargoyle, 6)]
        [TestCase(MonsterArchetype.Revenant, 1.5f)]
        [TestCase(MonsterArchetype.Brute, 4)]
        public void AttackerWarnsThenHitsStationaryHero(MonsterArchetype type, float distance)
        {
            int warnings = 0;
            bus.Subscribe<ThreatIndicatorEvent>(e => { if (e.Duration > 0) warnings++; });
            var actor = Spawn(type, distance);
            ai.Step(.5f);
            Assert.Positive(warnings);
            ai.Step(1.25f);
            Assert.Less(player.Life, player.MaxLife);
            if (type == MonsterArchetype.Bomber) Assert.False(actor.IsAlive);
            if (type == MonsterArchetype.Summoner) Assert.AreSame(actor, ai.Monsters[1].Summoner);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VaultTunnelRoutesAroundPierInBothDirections(bool reverse)
        {
            layout.IsVault = true;
            layout.Rooms.Add(new RoomData { Center = Vector3.zero, Size = Vector3.one * 40 });
            layout.Rooms.Add(new RoomData { Center = Vector3.forward * 56, Size = Vector3.one * 40 });
            var edge = new RoomConnection { From = 0, To = 1, Start = Vector3.forward * 20, End = Vector3.forward * 36 };
            layout.Connections.Add(edge);
            ai.Initialize(layout, player, bus);
            var mid = Vector3.forward * 28;
            var pier = new GameObject("Pier");
            pier.transform.SetParent(ai.transform);
            pier.transform.position = mid + Vector3.right * .4f + Vector3.up * 2;
            pier.AddComponent<BoxCollider>().size = new Vector3(2.2f, 4, 2.2f);
            Physics.SyncTransforms();
            var from = reverse ? edge.End : edge.Start;
            var goal = reverse ? edge.Start : edge.End;
            Assert.AreEqual(mid - Vector3.right * 2.3f, ai.Navigator.Waypoint(from, goal));
            Assert.AreEqual(-1.2f, ai.Navigator.Project(mid, .5f).x, .001f);
            player.Transform.position = goal;
            var actor = Spawn(MonsterArchetype.Swarmer, from.z);
            ai.Step(3.5f);
            Assert.Less(Vector3.Distance(actor.transform.position, goal), 2);
        }

        MonsterHazard Windup()
        {
            for (int i = 0; i < 30 && ai.Hazards.Count == 0; i++) ai.Step(.02f);
            Assert.IsNotEmpty(ai.Hazards);
            return ai.Hazards[0];
        }

        [TestCase(MonsterArchetype.Swarmer, 5.8f, 22)]
        [TestCase(MonsterArchetype.Revenant, 5.0f, 30)]
        [TestCase(MonsterArchetype.Brute, 4.6f, 38)]
        [TestCase(MonsterArchetype.ShieldKnight, 4.1f, 33)]
        public void SwipeTracksSidestepAndLungesOnce(MonsterArchetype type, float speed, float power)
        {
            var actor = Spawn(type, 1.3f);
            Assert.AreEqual(speed, actor.Speed);
            Assert.AreEqual(power, actor.Power);
            var swipe = Windup();
            Assert.AreEqual(HazardShape.MeleeSwipe, swipe.Shape);
            Assert.That(swipe.Delay, Is.InRange(.22f, .30f));
            Assert.That(swipe.Radius, Is.InRange(1.35f, 1.65f));
            var start = actor.transform.position;
            player.Transform.position = start + Vector3.right * 2;
            ai.Step(.1f);
            Assert.AreEqual(1.1f, swipe.Aim.x, .001);
            Assert.AreEqual(player.MaxLife, player.Life);
            ai.Step(.25f);
            Assert.AreEqual(1.1f, actor.transform.position.x, .001);
            Assert.AreEqual(player.MaxLife - power, player.Life);
        }

        [Test]
        public void StaticOverloadCancelsWindingSwipe()
        {
            var hero = CharacterState.Create("Hero");
            var engine = player.Transform.gameObject.AddComponent<CombatEngine>();
            engine.Initialize(hero, StatBlock.Baseline, bus);
            var actor = Spawn(MonsterArchetype.Brute, 1.5f);
            Windup();
            Physics.SyncTransforms();
            Assert.True(VaultAbilityCatalog.TryEquip(hero, SkillSlot.F, SkillId.ChainLightning, SupportGemId.FasterAttacksCasting));
            Assert.True(engine.TryCast(SkillSlot.F, Vector3.up, Vector3.forward));
            Assert.True(actor.Affected(Ailment.Shock));
            ai.Step(.5f);
            Assert.AreEqual(player.MaxLife, player.Life);
            Assert.IsEmpty(ai.Hazards);
        }

        [Test]
        public void PassiveBlockMitigatesMonsterSwipe()
        {
            var hero = CharacterState.Create("Hero");
            var engine = player.Transform.gameObject.AddComponent<CombatEngine>();
            var stats = StatBlock.Baseline;
            stats.BlockChance = 50;
            engine.Initialize(hero, stats, bus);
            ai.Initialize(layout, engine, bus);
            Spawn(MonsterArchetype.Swarmer, 1.5f);
            var swipe = Windup();
            HitEvent landed = default;
            bus.Subscribe<HitEvent>(e => { if (ReferenceEquals(e.Target, engine)) landed = e; });
            ai.Step(swipe.Delay - swipe.Age + .02f);
            Assert.True(landed.Result.Blocked);
            Assert.AreEqual(landed.Hit.Damage * .4f, engine.MaxLife - engine.Life, .001f);
        }

        [Test]
        public void VaultGuardDisengagesOnlyAfterSustainedLossOfSightBeyondLeash()
        {
            layout.IsVault = true;
            layout.Spawns.Add(new MonsterSpawnData { Archetype = MonsterArchetype.Swarmer });
            player.Transform.position = Vector3.forward * 100;
            ai.Initialize(layout, player, bus);
            ai.SpawnLayout();
            var actor = ai.Monsters[0];
            ai.Step(.1f);
            Assert.False(actor.Engaged);
            actor.transform.position = Vector3.forward * 37;
            actor.Engage();
            ai.Step(4);
            Assert.True(actor.Engaged);
            var gate = new GameObject("Gate");
            gate.transform.SetParent(ai.transform);
            gate.transform.position = new Vector3(0, 1, 89);
            gate.AddComponent<BoxCollider>().size = new Vector3(100, 5, 1);
            Physics.SyncTransforms();
            ai.Step(3.4f);
            Assert.True(actor.Engaged);
            ai.Step(.2f);
            Assert.False(actor.Engaged);
            Assert.True(actor.ReturningHome);
            ai.Step(16);
            Assert.False(actor.ReturningHome);
            Assert.Less(Vector3.Distance(actor.HomePosition, actor.transform.position), .6f);
        }

        [Test]
        public void BalconyArcherAimsDownToGroundFloor()
        {
            ai.Spawn(new MonsterSpawnData { Archetype = MonsterArchetype.Archer, Position = new Vector3(0, 5, 10) });
            ai.Step(2);
            Assert.Less(player.Life, player.MaxLife);
        }

        [Test]
        public void GoblinFleesWithoutAttacking()
        {
            var goblin = Spawn(MonsterArchetype.TreasureGoblin, 2);
            ai.Step(1);
            Assert.Greater(goblin.transform.position.z, 5);
            Assert.IsEmpty(ai.Hazards);
        }

        [Test]
        public void DodgeOutOfCultistBeam()
        {
            Spawn(MonsterArchetype.BeamCultist, 8);
            ai.Step(.5f);
            Assert.AreEqual(HazardShape.Beam, ai.Hazards[0].Shape);
            player.Transform.position += Vector3.right * 3;
            ai.Step(2);
            Assert.AreEqual(player.MaxLife, player.Life);
        }

        [Test]
        public void KnightGuardsFrontAndYieldsToKnockbackFromBehind()
        {
            var knight = Spawn(MonsterArchetype.ShieldKnight, 5);
            var front = knight.TakeDamage(Hit(10));
            Assert.True(front.Blocked);
            Assert.AreEqual(2, front.DamageDealt, .001);
            var rear = Hit(10);
            rear.Direction = Vector3.back;
            rear.Knockback = 8;
            Assert.False(knight.TakeDamage(rear).Blocked);
            ai.Step(.1f);
            Assert.Less(knight.transform.position.z, 4.5f);
        }

        [Test]
        public void PoisonStacksAndIgniteKillsExactlyOnceWithOriginalAttribution()
        {
            var actor = Spawn(MonsterArchetype.Golem, 10);
            int kills = 0, numbers = 0;
            bus.Subscribe<DamageNumberEvent>(_ => numbers++);
            bus.Subscribe<MonsterKilledEvent>(e =>
            {
                kills++;
                Assert.AreSame(actor.Data, e.Monster);
                Assert.AreSame(player.Transform.gameObject, e.Killer);
                actor.TakeDamage(Hit(999));
            });
            actor.TakeDamage(Hit(10, Ailment.Poison, .5f));
            actor.TakeDamage(Hit(10, Ailment.Poison, .5f));
            ai.Step(.51f);
            Assert.AreEqual(actor.MaxLife - 21.4f, actor.Life, .01f);
            actor.TakeDamage(Hit(actor.MaxLife - 25f, Ailment.Ignite));
            ai.Step(.6f);
            Assert.Greater(numbers, 3);
            Assert.AreEqual(1, kills);
            Assert.False(actor.IsAlive);
        }

        [Test]
        public void ChillAndFreezeSlowAndShatterWhileShockAmplifies()
        {
            var actor = Spawn(MonsterArchetype.Revenant, 10);
            float speed = actor.Speed;
            actor.TakeDamage(Hit(0, Ailment.Chill));
            Assert.Less(actor.Speed, speed);
            actor.TakeDamage(Hit(0, Ailment.Freeze));
            actor.TakeDamage(Hit(0, Ailment.Shock));
            ai.Step(.5f);
            Assert.AreEqual(10, actor.transform.position.z);
            Assert.AreEqual(13, actor.TakeDamage(Hit(10)).DamageDealt, .01f);
            actor.TakeDamage(Hit(actor.MaxLife));
            Assert.True(actor.Shattered);
        }

        [Test]
        public void BleedingDealsMoreWhileMoving()
        {
            var walking = Spawn(MonsterArchetype.Golem, 10);
            var stationary = Spawn(MonsterArchetype.Golem, 1.5f);
            walking.TakeDamage(Hit(10, Ailment.Bleed));
            stationary.TakeDamage(Hit(10, Ailment.Bleed));
            ai.Step(.6f);
            Assert.Less(walking.Life, stationary.Life);
        }

        [TestCase(BossId.Malakor)]
        [TestCase(BossId.Vaelith)]
        [TestCase(BossId.Ignaroth)]
        [TestCase(BossId.AstralRiftGuardian)]
        public void BossAcceleratesAndRemainsDangerousAcrossThreePhases(BossId id)
        {
            var boss = ai.Spawn(new MonsterSpawnData { Boss = id, Rank = MonsterRank.Boss, Position = Vector3.forward * 5 });
            float startingPower = boss.Power;
            for (int phase = 1; phase <= 3; phase++)
            {
                Assert.AreEqual(phase, boss.Phase);
                float before = player.Life;
                ai.Step(3.4f);
                Assert.Less(player.Life, before);
                if (phase < 3) boss.TakeDamage(Hit(.35f * boss.MaxLife));
            }
            Assert.Greater(boss.Power, startingPower);
        }

        [Test]
        public void DeterministicUniqueRollsAndLayoutCleanup()
        {
            var elite = new MonsterSpawnData { Rank = MonsterRank.Rare };
            layout.Spawns.Add(elite);
            layout.Spawns.Add(new MonsterSpawnData { Rank = MonsterRank.Boss, Boss = BossId.AstralRiftGuardian });
            ai.SpawnLayout();
            Assert.AreEqual(1, ai.Monsters.Count);
            Assert.That(elite.Affixes.Count, Is.InRange(2, 4));
            CollectionAssert.AllItemsAreUnique(elite.Affixes);
            ai.Initialize(layout, player, bus);
            CollectionAssert.AreEqual(elite.Affixes, ai.Spawn(new MonsterSpawnData { Rank = MonsterRank.Rare }).Affixes);
            ai.Clear();
            Assert.IsEmpty(ai.Monsters);
            Assert.IsEmpty(ai.Hazards);
            Assert.AreEqual(0, ai.transform.childCount);
        }

        [TestCase(EliteAffix.ArcaneLaserBeam, HazardShape.Rotor)]
        [TestCase(EliteAffix.Mortar, HazardShape.Mortar)]
        [TestCase(EliteAffix.FrozenPulse, HazardShape.Impact)]
        public void ActiveAffixEmitsWarning(EliteAffix affix, HazardShape shape)
        {
            Spawn(MonsterArchetype.Golem, 10, affix);
            ai.Step(1.6f);
            Assert.AreEqual(shape, ai.Hazards[0].Shape);
            Assert.Less(ai.Hazards[0].Age, ai.Hazards[0].Delay);
        }

        [Test]
        public void MoltenExplosionOutlivesCaster()
        {
            var actor = Spawn(MonsterArchetype.Swarmer, 2, EliteAffix.Molten);
            actor.TakeDamage(Hit(999));
            ai.Step(1.1f);
            Assert.Less(player.Life, player.MaxLife);
        }

        [Test]
        public void AvengerHasteDrainAndShieldingChangeActualCombat()
        {
            var actor = Spawn(MonsterArchetype.Swarmer, 1.2f, EliteAffix.Avenger, EliteAffix.Hasted,
                EliteAffix.Vampiric, EliteAffix.Shielding);
            var other = Spawn(MonsterArchetype.Swarmer, 4);
            Assert.Greater(actor.Speed, other.Speed);
            other.TakeDamage(Hit(999));
            Assert.AreEqual(1, actor.AvengerStacks);
            actor.TakeDamage(Hit(20));
            float wounded = actor.Life;
            ai.Step(4.2f);
            Assert.Greater(actor.Life, wounded);
            Assert.True(actor.TakeDamage(Hit(999)).Blocked);
        }

        [Test]
        public void ClosedGatePreventsAggroAndStopsAnArrowInFlight()
        {
            var gate = new GameObject("Gate");
            try
            {
                gate.transform.position = new Vector3(0, 1.5f, 6);
                var blocker = gate.AddComponent<BoxCollider>();
                blocker.size = new Vector3(6, 3, .4f);
                Physics.SyncTransforms();
                var actor = Spawn(MonsterArchetype.Archer, 12);
                ai.Step(1);
                Assert.False(actor.Engaged);
                blocker.enabled = false;
                ai.Step(.5f);
                Assert.AreEqual(HazardShape.Bolt, ai.Hazards[0].Shape);
                blocker.enabled = true;
                Physics.SyncTransforms();
                ai.Step(1.5f);
                Assert.AreEqual(player.MaxLife, player.Life);
            }
            finally { Object.DestroyImmediate(gate); }
        }

        [Test]
        public void RotorSweepsIntoTargetOffItsStartingAxis()
        {
            var caster = Spawn(MonsterArchetype.Golem, 7, EliteAffix.ArcaneLaserBeam);
            ai.Step(1.6f);
            var rotor = ai.Hazards[0];
            player.Transform.position = rotor.Origin + Vector3.right * 6;
            ai.Step(1.3f);
            Assert.AreEqual(player.MaxLife, player.Life);
            ai.Step(.65f);
            Assert.Less(player.Life, player.MaxLife);
            Assert.True(caster.IsAlive);
        }

        [Test]
        public void TeleporterClosesDistance()
        {
            var actor = Spawn(MonsterArchetype.Golem, 16, EliteAffix.Teleporter);
            ai.Step(3.1f);
            Assert.Less(actor.transform.position.magnitude, 3);
        }

        [Test]
        public void PostThawFreezeImmunityConvertsImmediateRefreezeToChill()
        {
            var actor = Spawn(MonsterArchetype.Golem, 10);
            float baseSpeed = actor.Speed;
            actor.TakeDamage(Hit(0, Ailment.Freeze, .5f));
            Assert.True(actor.Affected(Ailment.Freeze));
            ai.Step(.55f);
            Assert.False(actor.Affected(Ailment.Freeze));
            actor.TakeDamage(Hit(0, Ailment.Freeze, 2f));
            Assert.False(actor.Affected(Ailment.Freeze));
            Assert.True(actor.Affected(Ailment.Chill));
            Assert.Less(actor.Speed, baseSpeed);
            ai.Step(1.65f);
            actor.TakeDamage(Hit(0, Ailment.Freeze, 2f));
            Assert.True(actor.Affected(Ailment.Freeze));
        }

        [Test]
        public void AlertPackWakesNearbyUnobstructedPackmateOnly()
        {
            var wall = new GameObject("PackWall");
            try
            {
                wall.transform.position = new Vector3(3, 1.5f, 12);
                wall.AddComponent<BoxCollider>().size = new Vector3(.4f, 3, 6);
                Physics.SyncTransforms();

                var source = Spawn(MonsterArchetype.Swarmer, 12);
                var near = Spawn(MonsterArchetype.Swarmer, 18);
                var far = Spawn(MonsterArchetype.Swarmer, 23);
                var walled = ai.Spawn(new MonsterSpawnData { Archetype = MonsterArchetype.Swarmer, Position = new Vector3(6, 0, 12) });
                Assert.False(source.Engaged);
                Assert.False(near.Engaged);
                Assert.False(far.Engaged);
                Assert.False(walled.Engaged);

                source.TakeDamage(Hit(5));
                Assert.True(source.Engaged);
                Assert.True(near.Engaged);
                Assert.False(far.Engaged);
                Assert.False(walled.Engaged);
            }
            finally { Object.DestroyImmediate(wall); }
        }
    }
}
