using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests
{
    public sealed class WorldDungeonTests
    {
        WorldRuntime world;
        GameEventBus bus;
        WorldHooks hooks;
        List<MonsterSpawnData> spawned;

        [SetUp]
        public void Setup()
        {
            bus = new GameEventBus();
            spawned = new List<MonsterSpawnData>();
            hooks = new WorldHooks { Spawn = spawned.Add };
        }

        [TearDown]
        public void Clean()
        {
            if (world) world.Clear();
        }

        void Build(ActId act, int floor = 2)
            => world = WorldRuntime.Build(DungeonGenerator3D.Generate(act,floor,493),bus,hooks);

        [TestCase(ActId.SunkenCatacombs)]
        [TestCase(ActId.FrostspireBastion)]
        [TestCase(ActId.CinderforgeCaldera)]
        [TestCase(ActId.AstralRift)]
        public void LayoutIsDeterministicConnectedAndSeparated(ActId act)
        {
            for (int seed = -20; seed < 20; ++seed)
            {
                int floor = (seed & 1) + 1;
                var layout = DungeonGenerator3D.Generate(act,floor,seed);
                Assert.AreEqual(JsonUtility.ToJson(layout),JsonUtility.ToJson(DungeonGenerator3D.Generate(act,floor,seed)));
                var seen = new HashSet<int> { 0 };
                foreach (var c in layout.Connections)
                {
                    Assert.IsTrue(seen.Contains(c.From));
                    Assert.IsTrue(seen.Add(c.To));
                    Assert.AreEqual(layout.Rooms[c.From].Center.y,c.Start.y);
                    Assert.AreEqual(layout.Rooms[c.To].Center.y,c.End.y);
                    Assert.Less(Mathf.Abs((c.End-c.Start).normalized.y),.5f);
                }
                Assert.AreEqual(layout.Rooms.Count,seen.Count);
                foreach (var room in layout.Rooms)
                foreach (var other in layout.Rooms)
                {
                    if (other == room) continue;
                    Assert.IsFalse(new Bounds(room.Center,room.Size).Intersects(new Bounds(other.Center,other.Size)));
                }
                var boss = layout.Spawns.SingleOrDefault(s => s.Rank == MonsterRank.Boss);
                if (act == ActId.AstralRift || floor == 2) Assert.AreEqual((BossId)((int)act - 1),boss.Boss);
                else Assert.IsNull(boss);
                Assert.IsTrue(layout.Spawns.Any(s => s.Archetype == MonsterArchetype.TreasureGoblin));
                Assert.IsTrue(layout.Spawns.Any(s => s.Rank == MonsterRank.Rare));
                foreach (var m in layout.Spawns)
                {
                    Assert.AreEqual(m.Affixes.Count,m.Affixes.Distinct().Count());
                    if (m.Rank == MonsterRank.Champion || m.Rank == MonsterRank.Rare)
                        Assert.That(m.Affixes.Count,Is.InRange(1,4));
                }
            }
        }

        [Test]
        public void StairAndBridgeCollidersMeetBothDecksAndLeaveHeadroom()
        {
            Build(ActId.FrostspireBastion);
            foreach (var c in world.Layout.Connections)
            {
                if (c.Type == ConnectionType.SecretWall || c.Type == ConnectionType.BossGate) continue;
                Vector3 offset = Vector3.Cross(Vector3.up,c.End - c.Start).normalized;
                foreach (float lane in new[] { -2f, 0, 2 })
                for (int i = -1; i <= 41; i++)
                {
                    var p = Vector3.LerpUnclamped(c.Start,c.End,i/40f) + offset * lane;
                    p.y = Mathf.Lerp(c.Start.y,c.End.y,i/40f);
                    Assert.IsTrue(Physics.Raycast(p + Vector3.up * .6f,Vector3.down,out var hit,1),$"{c.Type} at {p}");
                    Assert.AreEqual(p.y,hit.point.y,.025f,$"{c.Type} at {p}");
                    Assert.IsFalse(Physics.CheckCapsule(p + Vector3.up * .55f,p + Vector3.up * 1.5f,.33f));
                }
            }
        }

        [Test]
        public void RiftSpawnsGuardianOnceAndOnlyOpensExitAfterBoss()
        {
            Build(ActId.AstralRift);
            var exit = world.Objects.Single(o => o.Kind == WorldObjectKind.Exit);
            Assert.IsFalse(world.GateOpen);
            Assert.IsFalse(exit.Available);
            foreach (var m in world.Layout.Spawns.Where(m => m.Rank != MonsterRank.Boss))
            {
                Kill(m);
                float progress = world.RiftProgress;
                Kill(m);
                Assert.AreEqual(progress,world.RiftProgress);
            }
            Assert.IsTrue(world.GateOpen);
            Assert.AreEqual(1,world.RiftProgress);
            Assert.AreEqual(BossId.AstralRiftGuardian,spawned.Single().Boss);
            Kill(spawned.Single());
            Assert.IsTrue(exit.Available);
        }

        void Kill(MonsterSpawnData data) => bus.Publish(new MonsterKilledEvent { Monster = data });

        [Test]
        public void CampaignGateAndSecretWallRespondIndependently()
        {
            Build(ActId.CinderforgeCaldera);
            var wall = world.Targets.Single(t => t.Kind == TargetKind.SecretWall);
            Assert.IsTrue(wall.TakeDamage(new CombatHitInfo { Damage = 50 }).Killed);
            Assert.IsFalse(wall.IsAlive);
            Assert.IsFalse(world.GateOpen);
            Kill(world.Layout.Spawns.Single(m => m.Rank == MonsterRank.Rare));
            Assert.IsTrue(world.GateOpen);
            Assert.IsEmpty(spawned);
        }

        [Test]
        public void CursedWavesAndShrinesAreSingleUse()
        {
            int rewards = 0;
            hooks.Reward = (_,rank) => { Assert.AreEqual(MonsterRank.Rare,rank); rewards++; };
            Build(ActId.SunkenCatacombs,1);
            var types = new HashSet<ShrineType>();
            bus.Subscribe<ShrineActivatedEvent>(e => Assert.IsTrue(types.Add(e.Shrine)));
            foreach (var o in world.Objects.Where(o => o.Shrine.HasValue))
            {
                o.Interact(null);
                o.Interact(null);
            }
            Assert.AreEqual(5,types.Count);
            Assert.IsTrue(world.FortuneActive);
            var chest = world.Objects.Single(o => o.Kind == WorldObjectKind.CursedChest);
            chest.Interact(null);
            chest.Interact(null);
            for (int i = 3; i <= 5; i++)
            {
                Assert.AreEqual(i,spawned.Count);
                Assert.AreEqual(0,rewards);
                var wave = spawned.ToArray();
                spawned.Clear();
                foreach (var m in wave) Kill(m);
            }
            Assert.AreEqual(1,rewards);
        }

        [Test]
        public void PortalAltarAndTrainingDummyWorkWithoutPresentation()
        {
            Build(ActId.Sanctuary);
            var panels = new HashSet<PanelId>();
            bus.Subscribe<PanelRequestedEvent>(e => panels.Add(e.Panel));
            int portals = 0;
            bus.Subscribe<VaultInteractionEvent>(e => { if (e.Kind == VaultInteractionKind.VaultPortal) portals++; });
            foreach (var o in world.Objects) o.Interact(null);
            Assert.AreEqual(1,portals);
            Assert.AreEqual(6,panels.Count);
            Assert.True(panels.Contains(PanelId.MapDevice));
            var dummy = world.Targets.First();
            dummy.TakeDamage(new CombatHitInfo { Damage = 300 });
            Assert.AreEqual(100,dummy.Dps);
            Assert.AreEqual(dummy.MaxLife,dummy.Life);
        }

        [Test]
        public void AllBlueprintsAndTunnelPiersBlockBothSightlines()
        {
            var seen = new HashSet<VaultRoomTemplate>();
            for (int seed = 0; seed < 30 && seen.Count < 10; seed++)
            {
                var map = DungeonGenerator3D.GenerateVault(seed);
                if (map.Rooms.All(r => r.Tier == VaultRoomTier.Entry || seen.Contains(r.Template))) continue;
                world = WorldRuntime.Build(map,bus,hooks);
                foreach (var room in map.Rooms.Skip(1))
                {
                    seen.Add(room.Template);
                    var view = world.VaultView(map.Rooms.IndexOf(room));
                    Assert.False(Physics.CheckSphere(view.position,.4f),room.Template.ToString());
                    Assert.False(Physics.Raycast(view.position,view.rotation*Vector3.forward,2),room.Template.ToString());
                    foreach (var axis in new[] { Vector3.right,Vector3.forward,Vector3.back,Vector3.left })
                    {
                        var ray = room.Center + Vector3.up*1.7f - axis*18.5f;
                        Assert.True(Physics.RaycastAll(ray,axis,37).Any(h =>
                            h.collider.transform.name == $"{room.Tier} • {room.Template}"),$"{room.Template} {axis}");
                    }
                }
                foreach (var link in map.Connections)
                    Assert.True(Physics.Linecast(link.Start+Vector3.up,link.End+Vector3.up));
                world.Clear();
            }
            Assert.AreEqual(10,seen.Count);
        }

        [Test]
        public void PlunderResolvesOnceAndGuardianLocksSurviveUntilDefeat()
        {
            var map = DungeonGenerator3D.GenerateVault(5,VaultObjectiveKind.GuardianHunt);
            world = WorldRuntime.Build(map,bus,hooks);
            var hoard = world.Objects.Where(o => o.Kind == WorldObjectKind.Chest && map.Chests[o.VaultIndex].GuardianLocked).ToList();
            Assert.AreEqual(3,hoard.Count);
            Assert.True(hoard.All(o => !o.Available));
            Kill(map.Spawns.Single(s => s.Rank == MonsterRank.Boss));
            Assert.True(hoard.All(o => o.Available));
            int paid = 0;
            bus.Subscribe<VaultLootEvent>(_ => paid++);
            foreach (var o in world.Objects.Where(o => o.Available && o.TryGetComponent<WorldTarget>(out _)))
            {
                var t = o.GetComponent<WorldTarget>();
                bool simple = o.VaultKind == VaultInteractionKind.CoinPile ||
                    o.Kind == WorldObjectKind.Chest && map.Chests[o.VaultIndex].Kind == VaultChestKind.Wooden;
                var hit = new CombatHitInfo { Damage = 999 };
                int before = paid;
                Assert.AreEqual(simple,t.TakeDamage(hit).Killed);
                if (!simple) Assert.True(t.TakeDamage(hit).Killed);
                o.Interact(null);
                Assert.AreEqual(before+1,paid);
            }
            Assert.Positive(paid);
            world.UnsealGuardianHoard();
            Assert.True(hoard.All(o => !o.Available));
        }

        [TestCase(SkillId.Fireball)]
        [TestCase(SkillId.LeapSlam)]
        public void HeavyHitShattersOreAndProcCannotDoubleCount(SkillId skill)
        {
            world = WorldRuntime.Build(DungeonGenerator3D.GenerateVault(23),bus,hooks);
            var ore = world.Objects.First(o => o.VaultKind == VaultInteractionKind.VaultOre);
            var target = ore.GetComponent<WorldTarget>();
            int events = 0;
            bus.Subscribe<VaultLootEvent>(_ => events++);
            target.TakeDamage(new CombatHitInfo { Damage = 200, Flags = HitFlags.LegendaryProc });
            Assert.AreEqual(2,target.Life);
            Assert.True(target.TakeDamage(new CombatHitInfo { Damage = 1, Skill = skill }).Killed);
            ore.Interact(null);
            Assert.AreEqual(1,events);
        }

        [Test]
        public void CageWavesAreSpacedByTwoPointFourSeconds()
        {
            var actor = new GameObject();
            try
            {
                hooks.Player = actor.transform;
                world = WorldRuntime.Build(DungeonGenerator3D.GenerateVault(15),bus,hooks);
                int waves = 0;
                bus.Subscribe<SpawnerEvent>(e => { if (e.SpawnerIndex == 0 && e.Kind == SpawnerEventKind.Wave) waves++; });
                var position = world.Layout.Spawners[0].Position;
                actor.transform.position = position+Vector3.up*12.01f;
                world.TickVault(.1f);
                Assert.Zero(waves);
                actor.transform.position = position+Vector3.up*12;
                world.TickVault(.1f);
                world.TickVault(2.39f);
                Assert.AreEqual(1,waves);
                world.TickVault(.011f);
                Assert.AreEqual(2,waves);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void RitualPausesOutsideRadiusAndCannotCompleteTwice()
        {
            var actor = new GameObject();
            try
            {
                hooks.Player = actor.transform;
                int completed = 0;
                hooks.BrazierCompleted = _ => completed++;
                world = WorldRuntime.Build(DungeonGenerator3D.GenerateVault(12,VaultObjectiveKind.Braziers),bus,hooks);
                var prop = world.Objects.First(o => o.VaultKind == VaultInteractionKind.Brazier);
                prop.Interact(actor);
                actor.transform.position = prop.transform.position + Vector3.up*9.1f;
                world.TickVault(10);
                actor.transform.position = prop.transform.position;
                world.TickVault(7.9f);
                Assert.Zero(completed);
                world.TickVault(.11f);
                Assert.AreEqual(1,completed);
                foreach (var unit in spawned.ToArray()) Kill(unit);
                Assert.AreEqual(1,completed);
            }
            finally { Object.DestroyImmediate(actor); }
        }

        [Test]
        public void FilterAndPickupPreserveItemsOnFailure()
        {
            Build(ActId.SunkenCatacombs);
            int events = 0;
            bus.Subscribe<LootDroppedEvent>(_ => events++);
            var item = new ItemData { Id = "a", Name = "Boots", Rarity = Rarity.Rare };
            var loot = world.Drop(item,world.Layout.PlayerSpawn);
            loot.Land();
            Assert.AreEqual(1,events);
            Assert.IsTrue(loot.Visible);
            Assert.AreEqual(.045f,loot.Landing.y,.01f);
            world.SetFilter(LootFilterLevel.LegendaryPlus);
            Assert.IsFalse(loot.Visible);
            Assert.IsTrue(WorldLoot.Matches(Rarity.Set,world.Filter));
            Assert.AreEqual(LootFilterLevel.All,world.CycleFilter());
            hooks.Pickup = _ => false;
            loot.Interaction.Interact(null);
            Assert.AreEqual(1,world.Loot.Count);
            hooks.Pickup = i => i == item;
            loot.Interaction.Interact(null);
            Assert.IsEmpty(world.Loot);
        }

        [Test]
        public void BarrelChainDamagesNearbyPropsOnlyOnce()
        {
            Build(ActId.SunkenCatacombs);
            var barrel = world.Targets.First(t => t.Kind == TargetKind.Barrel);
            var urn = world.Targets.First(t => t.Kind == TargetKind.Urn);
            var crate = world.Targets.First(t => t.Kind == TargetKind.Crate);
            urn.transform.position = barrel.transform.position + Vector3.right * 1.5f;
            Physics.SyncTransforms();
            int rewards = 0;
            hooks.Reward = (_,_) => rewards++;
            Assert.IsTrue(barrel.TakeDamage(new CombatHitInfo { Damage = 4 }).Killed);
            Assert.IsFalse(urn.IsAlive);
            Assert.IsTrue(crate.IsAlive);
            Assert.IsFalse(barrel.TakeDamage(new CombatHitInfo { Damage = 4 }).Killed);
            Assert.AreEqual(1,rewards);
        }

        [Test]
        public void WaystoneSeedAndPackModifierControlLayout()
        {
            var stone = new WaystoneData { Seed = 108, Tier = 15 };
            var ordinary = DungeonGenerator3D.Generate(ActId.AstralRift,1,333,stone);
            stone.Modifiers.Add(WaystoneModifier.ExtraElites);
            var extra = DungeonGenerator3D.Generate(ActId.AstralRift,1,121,stone);
            Assert.AreEqual(108,extra.Seed);
            Assert.AreEqual(ordinary.BossSpawn,extra.BossSpawn);
            Assert.Greater(extra.Spawns.Count(m => m.Rank == MonsterRank.Champion),
                ordinary.Spawns.Count(m => m.Rank == MonsterRank.Champion));
            Assert.AreEqual(4,extra.Spawns.Single(m => m.Rank == MonsterRank.Rare).Affixes.Count);
        }

        [Test]
        public void FloorOneExitRequestsNextFloor()
        {
            Build(ActId.SunkenCatacombs,1);
            TravelRequestedEvent request = default;
            bus.Subscribe<TravelRequestedEvent>(e => request = e);
            world.Objects.Single(o => o.Kind == WorldObjectKind.Exit).Interact(null);
            Assert.AreEqual(ActId.SunkenCatacombs,request.Act);
            Assert.AreEqual(2,request.Floor);
        }
    }
}
