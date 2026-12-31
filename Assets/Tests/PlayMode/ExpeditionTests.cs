using System.Collections;
using System.Linq;
using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Ashenfall.Core.VaultInteractionKind;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class ExpeditionTests : VaultFixture
    {
        [Test]
        public void LegacyFloorAndKillBountyMigrateWithoutUnlockingTravel()
        {
            StartHero(Class.Vanguard);
            Hero.Act = ActId.FrostspireBastion;
            Hero.Floor = 2;
            Hero.Waypoints.Add(Hero.Act);
            Hero.Waypoints.Add(ActId.AstralRift);
            Hero.Waystones.Add(new WaystoneData { Tier = 1 });
            Hero.Bounties[0].Kind = VaultProgressKind.Kills;
            Hero.SkillBar[1].HasSkill = true;
            Hero.SkillBar[2].Skill = SkillId.ShieldBash;
            Hero.Skills.Clear();
            Reload();
            Assert.AreEqual(ActId.Sanctuary, Hero.Act);
            Assert.False(Hero.SkillBar[1].HasSkill);
            Assert.AreEqual(SkillId.LeapSlam, Hero.SkillBar[2].Skill);
            Assert.True(VaultAbilityCatalog.All.All(a => Hero.Skills.Contains(a.Skill)));
            Assert.True(Hero.Bounties.All(b => VaultChallenges.IsGoal(b.Kind)));
            Assert.False(Game.Travel(ActId.FrostspireBastion));
            Game.ShowPanel(PanelId.MapDevice);
            Assert.False(Game.OpenRift(0));
            Assert.AreEqual(1, Hero.Waystones.Count);
        }

        [Test]
        public void PortalUsesSavedCrystalAndJournalRoutesToBingo()
        {
            StartHero(Class.Vanguard);
            Use(WorldObjectKind.MapDevice);
            Game.Actions.Vault.SelectCrystal((int)VaultTheme.VerdantOvergrowth, (int)VaultObjectiveKind.ElixirRush);
            Reload();
            Use(WorldObjectKind.Waypoint);
            Assert.True(Map.IsVault);
            Assert.AreEqual(VaultTheme.VerdantOvergrowth, Map.Theme);
            Assert.AreEqual(VaultObjectiveKind.ElixirRush, Map.Objective);
            Assert.AreEqual("Verdant Overgrowth  •  Lv 1", Game.Data.AreaName);
            Game.ShowPanel(PanelId.Quests);
            Assert.AreEqual(PanelId.Bingo, Game.UI.Panel);
        }

        [Test]
        public void BuiltRoomsBlockAllFourCentralRays([Values] VaultRoomTemplate template)
        {
            int seed = Enumerable.Range(0, 100).First(i => DungeonGenerator3D.GenerateVault(i).Rooms.Any(r =>
                r.Tier != VaultRoomTier.Entry && r.Template == template));
            Enter(seed: seed);
            foreach (var room in Map.Rooms.Where(r => r.Tier != VaultRoomTier.Entry && r.Template == template))
                foreach (var axis in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
                {
                    var ray = room.Center + Vector3.up * 1.7f - axis * 18.5f;
                    Assert.True(Physics.RaycastAll(ray, axis, 37).Any(h =>
                        h.collider.transform.name == $"{room.Tier} • {room.Template}"), $"{room.Template} {axis}");
                }
        }

        [TestCase(MonsterRank.Normal)]
        [TestCase(MonsterRank.Champion)]
        [TestCase(MonsterRank.Rare)]
        public void GuardsNeverPayOrFillElixir(MonsterRank rank)
        {
            Enter(VaultObjectiveKind.ElixirRush);
            var before = JsonUtility.ToJson(Hero);
            Defeat(Game.Monsters.Spawn(new MonsterSpawnData { Rank = rank, Position = Map.PlayerSpawn + Vector3.forward * 3 }));
            Assert.Zero(Run.ObjectiveProgress);
            Assert.AreEqual(before, JsonUtility.ToJson(Hero));
            Assert.IsEmpty(Game.World.Loot);
            Assert.IsEmpty(Run.PlunderFeed);
        }

        [Test]
        public void RareGoblinPaysCoinsAndCrystalsWithoutObjectiveCredit()
        {
            int seed = Enumerable.Range(0, 100).First(i => new DeterministicRng(i ^ 0x3dab).Chance(.125f));
            Enter(VaultObjectiveKind.ElixirRush, seed);
            var goblin = Game.Monsters.Monsters.Single(m => m.Data.Archetype == MonsterArchetype.TreasureGoblin);
            int gold = Hero.Gold;
            Defeat(goblin);
            Assert.Greater(Hero.Gold, gold);
            Assert.AreEqual(2, Hero.VeiledCrystals);
            Assert.Zero(Hero.Experience);
            Assert.Zero(Run.ObjectiveProgress);
            Assert.IsEmpty(Game.World.Loot);
        }

        [Test]
        public void ProximityRitualsCanFinishWithoutKillingDefenders()
        {
            Enter(VaultObjectiveKind.Braziers);
            Use(Prop(PatronAltar));
            Game.World.TickVault(8);
            Assert.True(Cache(VaultChestKind.Altar).Available);
            for (int i = 0; i < Run.ObjectiveGoal; i++)
            {
                var prop = Prop(Brazier);
                Use(prop);
                var origin = prop.transform.position;
                Game.Rig.Motor.Teleport(origin + Vector3.right * 9.1f);
                Game.World.TickVault(10);
                Game.Rig.Motor.Teleport(origin + Vector3.right * 8.9f);
                Game.World.TickVault(7.9f);
                Assert.AreEqual(i, Run.ObjectiveProgress);
                Game.World.TickVault(.11f);
                Assert.AreEqual(i + 1, Run.ObjectiveProgress);
            }
            Use(Prop(ExtractionPortal));
            Assert.True(Run.Summary.CrateEarned);
            Assert.Zero(Run.Summary.Kills);
        }

        [UnityTest]
        public IEnumerator MagnetHonorsFilterBagAndFourPointEightMetreRange()
        {
            Enter();
            Game.Monsters.AutoTick = false;
            var items = new Ashenfall.Items.ItemGenerator(12);
            var item = items.Generate(1, Rarity.Common);
            var loot = Game.World.Drop(item, Map.PlayerSpawn);
            loot.Land();
            Game.Rig.Motor.Teleport(loot.Landing + Vector3.right * 4.9f);
            yield return null;
            yield return null;
            Assert.IsEmpty(Hero.Inventory);
            Game.CycleFilter();
            Game.Rig.Motor.Teleport(loot.Landing + Vector3.right * 4.7f);
            yield return null;
            Assert.False(loot.Visible);
            while (Hero.Inventory.Count < GameLimits.BagSize) Hero.Inventory.Add(items.Generate(1, Rarity.Common));
            Game.World.SetFilter(LootFilterLevel.All);
            yield return null;
            Assert.True(loot.Visible);
            Hero.Inventory.RemoveAt(0);
            yield return null;
            yield return null;
            Assert.AreSame(item, Hero.Inventory.Last());
            Assert.IsEmpty(Game.World.Loot);
        }

        [Test]
        public void FeedCoalescesAndAgesOnlyDuringPlay()
        {
            Enter();
            Use(Prop(CoinPile));
            Game.TickVault(1);
            Use(Prop(CoinPile));
            var feed = Run.PlunderFeed;
            Assert.AreEqual(2, feed.Count);
            Assert.True(feed.All(row => row.Amount == Hero.Gold - 100 && row.RemainingSeconds == 2.4f));
            Game.ShowPanel(PanelId.Bingo);
            Game.TickVault(3);
            Assert.AreEqual(2, feed.Count);
            Game.ShowPanel(PanelId.None);
            Use(Cache(VaultChestKind.Gilded));
            Use(Prop(VaultOre));
            Assert.AreEqual(6, feed.Count);
            Game.TickVault(2.4f);
            Assert.IsEmpty(feed);
        }

        [UnityTest]
        public IEnumerator OneCleaveSmashesEntryClusterAndVacuumsEachDrop()
        {
            Enter();
            Game.Monsters.AutoTick = false;
            int pops = 0;
            Game.Events.Subscribe<PlunderPopEvent>(e =>
            {
                Assert.That(e.Pitch, Is.InRange(1f, 1.36f));
                pops++;
            });
            var poi = Map.Pois[0].Position;
            Game.Rig.Motor.Teleport(poi + Vector3.back * 2.65f);
            Cast(poi + Vector3.up);
            int drops = Game.World.Loot.Count;
            Assert.GreaterOrEqual(drops, 2);
            Assert.IsEmpty(Hero.Inventory);
            Assert.Positive(Hero.Experience);
            Assert.IsNotEmpty(Run.PlunderFeed);
            yield return new WaitForSeconds(1);
            Assert.IsEmpty(Game.World.Loot);
            Assert.AreEqual(drops, Hero.Inventory.Count);
            Assert.That(pops, Is.InRange(4 * drops, 7 * drops));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void TrackingSwipeHitsMovingPlayerAndRespectsGuardAndParry(bool guard, bool parry)
        {
            Enter();
            var start = Game.Rig.transform.position;
            var actor = Game.Monsters.Spawn(new MonsterSpawnData {
                Position = start + Vector3.forward * 1.7f, Archetype = MonsterArchetype.Brute });
            Physics.SyncTransforms();
            for (int i = 0; i < 200 && !Game.Monsters.Hazards.Any(h => h.Caster == actor); i++)
                Game.Monsters.Step(.01f);
            var swipe = Game.Monsters.Hazards.Single(h => h.Caster == actor);
            Assert.AreEqual(HazardShape.MeleeSwipe, swipe.Shape);
            var aim = swipe.Aim;
            Game.Rig.Motor.Teleport(start + Vector3.right);
            Look(actor.transform.position + Vector3.up);
            Game.Combat.SetBlocking(guard);
            if (!parry) Game.Combat.Tick(.3f);
            Game.Monsters.Step(.1f);
            Assert.Greater(swipe.Aim.x, aim.x);
            float life = Hero.Life;
            Game.Monsters.Step(.22f);
            if (parry) Assert.AreEqual(life, Hero.Life);
            else
            {
                Assert.Greater(Game.UI.HurtFlashAlpha, .35f);
                Assert.Positive(life - Hero.Life);
                if (guard) Assert.Less(life - Hero.Life, 10);
                else Assert.Greater(life - Hero.Life, 10);
            }
        }
    }
}
