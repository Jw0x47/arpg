using System;
using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using static Ashenfall.Core.VaultRoomTier;
using static Ashenfall.Core.VaultRoomTemplate;

namespace Ashenfall.Tests.EditMode
{
    public class VaultGenerationTests
    {
        static IEnumerable<DungeonLayoutData> Sample() =>
            Enumerable.Range(-32, 64).Select(seed => DungeonGenerator3D.GenerateVault(seed));

        [Test]
        public void LayoutJsonPreservesSeedAndNestedPlacements()
        {
            var map = DungeonGenerator3D.GenerateVault(-725, VaultObjectiveKind.Braziers);
            var json = JsonUtility.ToJson(map);
            var copy = JsonUtility.FromJson<DungeonLayoutData>(json);
            Assert.True(copy.IsVault);
            Assert.AreEqual(-725, copy.Seed);
            Assert.AreEqual(3, copy.ObjectiveProps.Count(p => p.DefenseWaves > 0));
            Assert.AreEqual(map.Spawners.Last().DungeonDoorIndex, copy.Spawners.Last().DungeonDoorIndex);
            Assert.AreEqual(map.Altars.Last().Position, copy.Altars.Last().Position);
            Assert.AreEqual(json, JsonUtility.ToJson(copy));
            Assert.AreEqual(json, JsonUtility.ToJson(DungeonGenerator3D.GenerateVault(-725, map.Objective)));
            Assert.AreNotSame(copy.Pois[0], map.Pois[0]);
        }

        [Test]
        public void PlacementDefaultsAreUnlockedAndIndependent()
        {
            var chest = new VaultChestData();
            Assert.AreEqual(-1, chest.PoiIndex);
            Assert.AreEqual(-1, chest.DungeonDoorIndex);
            Assert.AreEqual(-1, chest.AltarIndex);
            Assert.AreEqual(-1, new SpawnerData().DungeonDoorIndex);
            Assert.AreEqual(12, new SpawnerData().ActivationRadius);
            Assert.AreEqual(13, new UpdraftPadData().LaunchHeight);
            var first = new VaultUiData();
            first.ScavengerCounts[0]++;
            first.Beacons.Add(new HunterBeaconData());
            var second = new VaultUiData();
            Assert.IsEmpty(second.Beacons);
            CollectionAssert.AreEqual(new int[4], second.ScavengerCounts);
            Assert.False(new DungeonLayoutData().IsVault);
        }

        [Test]
        public void SeedsVaryRoutesAndProduceAllObjectivesAndJackpots()
        {
            var maps = Sample().ToList();
            Assert.Greater(maps.Select(m => string.Join(",", m.Rooms.Select(r => r.GridCoord))).Distinct().Count(), 4);
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(VaultObjectiveKind)), maps.Select(m => m.Objective).Distinct());
            CollectionAssert.AreEquivalent(new[] { VaultProgressKind.CoinPiles, VaultProgressKind.VaultOres,
                VaultProgressKind.Chests, VaultProgressKind.GildedChests, VaultProgressKind.OrnateChests, VaultProgressKind.LivingChests },
                maps.Select(m => m.ElixirJackpot).Distinct());
        }

        [Test]
        public void GridHasReciprocalCardinalExitsBranchesAndCyclesReachableFromEntry()
        {
            foreach (var m in Sample())
            {
                var rooms = m.Rooms;
                Assert.AreEqual(Entry, rooms[0].Tier);
                Assert.AreEqual(Vector2Int.zero, rooms[0].GridCoord);
                Assert.AreEqual(rooms.Count, rooms.Select(r => r.GridCoord).Distinct().Count());
                Assert.That(rooms.Count(r => r.Tier == Omega), Is.InRange(1, 2));
                Assert.AreEqual(4, rooms.Where(r => r.Tier == Common).Select(r => r.Template).Distinct().Count());
                var exits = new CompassDirection[rooms.Count];
                var graph = rooms.Select(_ => new HashSet<int>()).ToArray();
                foreach (var link in m.Connections)
                {
                    int a = link.From, b = link.To;
                    Assert.True(graph[a].Add(b) && graph[b].Add(a), "Duplicate tunnel");
                    var d = rooms[b].GridCoord - rooms[a].GridCoord;
                    Assert.AreEqual(1, d.sqrMagnitude);
                    var axis = new Vector3(d.x, 0, d.y);
                    Assert.AreEqual(axis, (link.End - link.Start).normalized);
                    Assert.AreEqual(rooms[a].Center + axis * (rooms[a].Size.x / 2), link.Start);
                    Assert.AreEqual(rooms[b].Center - axis * (rooms[b].Size.x / 2), link.End);
                    exits[a] |= Direction(d);
                    exits[b] |= Direction(-d);
                }
                CollectionAssert.AreEqual(exits, rooms.Select(r => r.CompassExits));
                Assert.True(graph.Any(g => g.Count >= 3));
                var seen = new HashSet<int>();
                void Visit(int room)
                {
                    if (seen.Add(room)) foreach (int next in graph[room]) Visit(next);
                }
                Visit(0);
                Assert.AreEqual(rooms.Count, seen.Count, $"Disconnected seed {m.Seed}");
                Assert.GreaterOrEqual(m.Connections.Count, rooms.Count, "No loop");
            }
        }

        [Test]
        public void SeededBiomesCanBeOverriddenWithoutChangingRooms()
        {
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(VaultTheme)),Sample().Select(m => m.Theme).Distinct());
            foreach (VaultTheme theme in Enum.GetValues(typeof(VaultTheme)))
            {
                var map = DungeonGenerator3D.GenerateVault(12,theme:theme);
                Assert.AreEqual(theme,map.Theme);
                CollectionAssert.AreEqual(DungeonGenerator3D.GenerateVault(12).Rooms.Select(r => r.Template),
                    map.Rooms.Select(r => r.Template));
            }
        }

        [Test]
        public void EveryClusterAndGuardHasWalkableGroundAndEveryDeckIsConnected()
        {
            foreach (var m in Sample().Take(12))
            {
                var nav = new Ashenfall.AI.SpatialNavigator3D(m);
                var positions = m.Pois.Select(p => p.Position).Concat(m.Chests.Select(c => c.Position))
                    .Concat(m.Spawns.Select(s => s.Position)).Concat(m.ObjectiveProps.Select(p => p.Position))
                    .Concat(m.Updrafts.Select(p => p.Position)).Concat(m.Altars.Select(a => a.Position));
                foreach (var point in positions)
                    Assert.Less((point-nav.Project(point)).sqrMagnitude,.001f,$"{m.Seed} {point}");
                for (int i = 0; i < m.Rooms.Count; i++)
                {
                    var room = m.Rooms[i];
                    var plan = new VaultRoomCatalog(room,m.DungeonDoors.Find(d => d.RoomIndex == i));
                    var seen = new HashSet<int>();
                    void Visit(int node)
                    {
                        if (!seen.Add(node)) return;
                        foreach (var (a,b,_) in plan.Links)
                            if (a == node) Visit(b);
                            else if (b == node) Visit(a);
                    }
                    Visit(0);
                    for (int j = 0; j < plan.Decks.Count; j++)
                        Assert.True(seen.Contains(j),$"{room.Template} {room.Tier} {plan.Decks[j].Center}");
                    if (room.Tier == Omega)
                    {
                        int nodes = m.Pois.Count(p => p.RoomIndex == i &&
                            p.Kind is PoiKind.CoinPile or PoiKind.VaultOre);
                        Assert.That(nodes + m.Chests.Count(c => c.RoomIndex == i),Is.InRange(10,14));
                    }
                }
                foreach (var group in m.Chests.Where(c => c.PoiIndex >= 0).GroupBy(c => c.PoiIndex))
                {
                    Assert.That(group.Count(),Is.InRange(2,4));
                    var poi = m.Pois[group.Key];
                    Assert.True(group.All(c => Vector3.Distance(poi.Position,c.Position) < 3));
                    if (m.Rooms[poi.RoomIndex].Tier == Entry || group.First().Kind == VaultChestKind.Wooden) continue;
                    Assert.That(m.Spawns.Count(s => Vector3.Distance(s.Position,poi.Position) < 3),Is.InRange(2,3));
                }
            }
        }

        static CompassDirection Direction(Vector2Int v) => v.x == 1 ? CompassDirection.East :
            v.x == -1 ? CompassDirection.West : v.y == 1 ? CompassDirection.North : CompassDirection.South;

        [TestCase(SunkenCistern, Common)]
        [TestCase(CentralSpire, Common)]
        [TestCase(SplitCanyon, Common)]
        [TestCase(CitadelAmphitheater, Common)]
        [TestCase(ForgeFoundry, Challenge)]
        [TestCase(FrozenGauntlet, Challenge)]
        [TestCase(CursedOssuary, Challenge)]
        [TestCase(SkyForgeOmega, Omega)]
        [TestCase(LivingCanopyOmega, Omega)]
        [TestCase(MotherlodeOmega, Omega)]
        public void TemplatePopulatesFourFloorsWithItsOwnEncountersAndTreasure(VaultRoomTemplate template, VaultRoomTier tier)
        {
            int matched = 0;
            foreach (var m in Sample())
            {
                int i = m.Rooms.FindIndex(r => r.Template == template && r.Tier == tier);
                if (i < 0) continue;
                ++matched;
                var room = m.Rooms[i];
                Assert.That(room.Size.x, Is.InRange(36, 42));
                Assert.AreEqual(room.Size.x, room.Size.z);
                Assert.GreaterOrEqual(room.Size.y, 24);
                var pois = m.Pois.Where(p => p.RoomIndex == i).ToArray();
                Assert.That(pois.Length, Is.InRange(5, template == MotherlodeOmega ? 14 : 10));
                CollectionAssert.AreEquivalent(new[] { -6f, 0, 6.5f, 13 }, pois.Select(p => p.Position.y).Distinct());
                var cages = m.Spawners.Where(s => s.RoomIndex == i && s.DungeonDoorIndex < 0).ToList();
                Assert.AreEqual(pois.Count(p => p.Kind == PoiKind.Combat), cages.Count);
                foreach (var cage in cages)
                {
                    Assert.AreEqual(PoiKind.Combat, m.Pois[cage.PoiIndex].Kind);
                    Assert.AreEqual(cage.Position, m.Pois[cage.PoiIndex].Position);
                    Assert.AreEqual(12, cage.ActivationRadius);
                    Assert.Greater(cage.WaveBudget, 1);
                    Assert.Greater(cage.WaveSize, 1);
                }
                Assert.True(m.Updrafts.Any(p => p.RoomIndex == i && p.LaunchHeight == 13));
                var chests = m.Chests.Where(c => c.RoomIndex == i && c.PoiIndex >= 0).ToList();
                if (tier == Omega) Assert.IsEmpty(cages);
                else Assert.True(cages.Any(c => c.Champion));
                if (tier == Challenge)
                {
                    Assert.GreaterOrEqual(cages.Count, 4);
                    Assert.True(cages.All(c => c.Champion));
                }
                if (tier == Challenge || template == SkyForgeOmega)
                {
                    Assert.That(chests.Count, tier == Omega ? Is.InRange(10,12) : Is.InRange(16,32));
                    CollectionAssert.AreEquivalent(new[] { VaultChestKind.Ornate, VaultChestKind.Gilded },
                        chests.Select(c => c.Kind).Distinct());
                }
                if (template == LivingCanopyOmega)
                {
                    Assert.True(chests.Any(c => c.Position.y == 13));
                    Assert.True(chests.All(c => c.Kind == VaultChestKind.Living));
                }
                if (template == MotherlodeOmega)
                    CollectionAssert.AreEquivalent(new[] { PoiKind.CoinPile, PoiKind.VaultOre }, pois.Select(p => p.Kind).Distinct());
            }
            Assert.Positive(matched, $"Missing {template}");
        }

        [Test]
        public void LockedCachesHaveExactlyOneKeyAndOneDefenderSource()
        {
            foreach (var m in Sample())
            {
                CollectionAssert.AreEquivalent(Enum.GetValues(typeof(PatronId)), m.Altars.Select(a => a.Patron));
                for (int i = 0; i < m.Altars.Count; i++)
                {
                    var prize = m.Chests.Single(c => c.AltarIndex == i);
                    Assert.AreEqual(-1, prize.DungeonDoorIndex);
                    Assert.AreEqual(VaultChestKind.Altar, prize.Kind);
                    Assert.AreEqual(m.Altars[i].RoomIndex, prize.RoomIndex);
                    Assert.Positive(m.Altars[i].RequiredKills);
                }
                CollectionAssert.AreEquivalent(new[] { -6f, 13f }, m.DungeonDoors.Select(d => d.Position.y));
                for (int i = 0; i < m.DungeonDoors.Count; i++)
                {
                    var cage = m.Spawners.Single(s => s.DungeonDoorIndex == i);
                    Assert.True(cage.Champion);
                    Assert.AreEqual(m.DungeonDoors[i].ChamberCenter, cage.Position);
                    var loot = m.Chests.Where(c => c.DungeonDoorIndex == i).ToArray();
                    Assert.That(loot.Length, Is.InRange(3, 5));
                    Assert.True(loot.All(c => c.RoomIndex == cage.RoomIndex && c.AltarIndex == -1 &&
                        c.Kind is VaultChestKind.Ornate or VaultChestKind.Gilded or VaultChestKind.Altar));
                }
            }
        }

        [Test]
        public void EverySeedHasEnoughSourcesToTurnInAllScavengerRelics()
        {
            foreach (var m in Sample())
            {
                var free = m.Chests.Where(c => c.AltarIndex < 0 && c.DungeonDoorIndex < 0).ToList();
                var available = new[] {
                    free.Count(c => c.Kind is VaultChestKind.Wooden or VaultChestKind.Ornate),
                    free.Count(c => c.Kind == VaultChestKind.Gilded),
                    free.Count(c => c.Kind == VaultChestKind.Living),
                    m.Pois.Count(p => p.Kind == PoiKind.VaultOre)
                };
                for (int i = 0; i < 4; ++i)
                    Assert.That(m.ScavengerNeeds[i], Is.InRange(1, available[i]), $"{m.Seed} {(ScavengerItemId)i}");
                Assert.AreEqual(100, m.ElixirGoal);
            }
        }

        [TestCase(VaultObjectiveKind.Monoliths, VaultInteractionKind.Monolith, 3, 5)]
        [TestCase(VaultObjectiveKind.Braziers, VaultInteractionKind.Brazier, 3, 3)]
        [TestCase(VaultObjectiveKind.ElixirRush, VaultInteractionKind.Lodestone, 1, 1)]
        [TestCase(VaultObjectiveKind.ScavengerHunt, VaultInteractionKind.ScavengerAltar, 1, 1)]
        [TestCase(VaultObjectiveKind.GuardianHunt, VaultInteractionKind.Guardian, 1, 1)]
        public void ObjectiveAnchorsMatchTheRequestedRun(VaultObjectiveKind kind, VaultInteractionKind prop, int min, int max)
        {
            var m = DungeonGenerator3D.GenerateVault(700, kind);
            Assert.AreEqual(kind, m.Objective);
            Assert.AreEqual(m.Exit, m.ObjectiveProps.Single(p => p.Kind == VaultInteractionKind.ExtractionPortal).Position);
            var boss = m.Spawns.Single(s => s.Rank == MonsterRank.Boss);
            Assert.AreEqual(BossId.AstralRiftGuardian, boss.Boss);
            Assert.AreEqual(MonsterRank.Boss, boss.Rank);
            Assert.AreEqual(m.Rooms.Single(r => r.Tier == Boss).Center, boss.Position);
            Assert.AreEqual(boss.Position, m.ObjectiveProps.Single(p => p.Kind == VaultInteractionKind.Guardian).Position);
            var targets = m.ObjectiveProps.Where(p => p.Kind == prop).ToArray();
            Assert.That(targets.Length, Is.InRange(min, max));
            Assert.AreEqual(targets.Length, targets.Select(p => p.RoomIndex).Distinct().Count());
            if (min > 1) Assert.GreaterOrEqual(targets.Select(p => p.Position.y).Distinct().Count(), 3);
            if (kind == VaultObjectiveKind.Braziers) Assert.True(targets.All(p => p.DefenseWaves >= 2));
        }

        [Test]
        public void OpenWorldBuildingsHaveRoofsStairConnectivityClearPoisAndOpenUpdrafts()
        {
            static bool OverlapsXZ(Bounds b, Vector3 local, float pad = 0f) =>
                local.x >= b.min.x - pad && local.x <= b.max.x + pad &&
                local.z >= b.min.z - pad && local.z <= b.max.z + pad;

            foreach (var m in Sample())
            {
                for (int i = 0; i < m.Rooms.Count; i++)
                {
                    var room = m.Rooms[i];
                    var door = m.DungeonDoors.Find(d => d.RoomIndex == i);
                    var plan = new VaultRoomCatalog(room, door);

                    if (room.Tier != Entry)
                    {
                        Assert.Greater(plan.Roofs.Count, 0, $"{room.Template} {room.Tier} missing roofs");
                        Assert.Greater(plan.BuildingFootprints.Count, 0, $"{room.Template} {room.Tier} missing building footprints");
                    }

                    // All 3 canonical stair ramps exist and connect -6 <-> 0 <-> 6.5 <-> 13.
                    var ramps = plan.Decks.Select((d, idx) => (d, idx)).Where(x => x.d.Ramp).ToList();
                    Assert.AreEqual(3, ramps.Count, $"{room.Template} {room.Tier} missing canonical ramps");
                    Assert.True(ramps.Any(r => r.d.Floor == -6f && r.d.Rise == 6f));
                    Assert.True(ramps.Any(r => r.d.Floor == 0f && r.d.Rise == 6.5f));
                    Assert.True(ramps.Any(r => r.d.Floor == 6.5f && r.d.Rise == 6.5f));

                    var seen = new HashSet<int>();
                    void Visit(int node)
                    {
                        if (seen.Add(node))
                            foreach (var (a, b, _) in plan.Links)
                                if (a == node) Visit(b);
                                else if (b == node) Visit(a);
                    }
                    Visit(0);
                    Assert.True(ramps.All(r => seen.Contains(r.idx)), $"{room.Template} ramp disconnected");
                    foreach (float elev in new[] { -6f, 0f, 6.5f, 13f })
                        Assert.True(seen.Any(idx => !plan.Decks[idx].Ramp && Mathf.Approximately(plan.Decks[idx].Floor, elev)),
                            $"{room.Template} missing connected deck at y={elev}");

                    // Zero PoiClusters and zero cluster chests overlap any Walls at matching elevation.
                    foreach (var pos in plan.PoiClusters)
                    {
                        Assert.False(plan.Walls.Any(w => w.min.y < pos.y + 1.5f && w.max.y > pos.y - .1f && OverlapsXZ(w, pos, .1f)),
                            $"{room.Template} {room.Tier} POI {pos} overlaps wall");
                    }
                    foreach (var chest in m.Chests.Where(c => c.RoomIndex == i && c.PoiIndex >= 0))
                    {
                        var local = chest.Position - room.Center;
                        Assert.False(plan.Walls.Any(w => w.min.y < local.y + 1.3f && w.max.y > local.y - .1f && OverlapsXZ(w, local, .1f)),
                            $"{room.Template} {room.Tier} chest {local} overlaps wall");
                    }

                    // All Updraft pads sit on y=0 walkable ground clear of decks/walls/roofs overhead (y=0.2..17)
                    // and pair with a connected +13m Sky-Terrace landing within 2.5m horizontal distance.
                    foreach (var pad in m.Updrafts.Where(u => u.RoomIndex == i))
                    {
                        Assert.AreEqual(0f, pad.Position.y, .001f);
                        var local = pad.Position - room.Center;
                        Assert.True(plan.Decks.Any(d => d.Floor == 0f && !d.Ramp &&
                            local.x >= d.Left && local.x <= d.Right && local.z >= d.South && local.z <= d.North),
                            $"{room.Template} updraft {local} not on walkable y=0 deck");
                        Assert.False(plan.Decks.Any(d => (d.Floor > .1f || d.Ramp) &&
                            local.x >= d.Left - 1.2f && local.x <= d.Right + 1.2f &&
                            local.z >= d.South - 1.2f && local.z <= d.North + 1.2f),
                            $"{room.Template} updraft {local} blocked overhead by upper deck or ramp");
                        Assert.False(plan.Walls.Any(w => w.min.y < 17f && w.max.y > .2f && OverlapsXZ(w, local, 1.2f)),
                            $"{room.Template} updraft {local} blocked by wall");
                        Assert.False(plan.Roofs.Any(r => r.min.y < 17f && r.max.y > .2f && OverlapsXZ(r, local, 1.2f)),
                            $"{room.Template} updraft {local} blocked by roof");

                        var landing = room.Tier == Boss && Vector3.Distance(local, plan.SecondPad) < .01f
                            ? plan.SecondPadLanding : plan.PadLanding;
                        Assert.LessOrEqual(Vector2.Distance(new Vector2(local.x, local.z), new Vector2(landing.x, landing.z)), 2.5f,
                            $"{room.Template} updraft {local} landing {landing} too far");
                        Assert.True(plan.Decks.Any(d => !d.Ramp && Mathf.Approximately(d.Floor, 13f) &&
                            landing.x >= d.Left && landing.x <= d.Right && landing.z >= d.South && landing.z <= d.North),
                            $"{room.Template} updraft {local} missing +13m landing deck at {landing}");
                    }
                }
            }
        }

        [Test]
        public void VaultRoomCatalogNeverProducesOverlappingFlatDecksOrWallCorners()
        {
            var cases = new List<(RoomData room, string label)>
            {
                (new RoomData { Tier = Entry, Template = SunkenCistern, Size = new Vector3(40, 24, 40) }, "Entry"),
                (new RoomData { Tier = Boss, Template = SunkenCistern, Size = new Vector3(40, 24, 40) }, "Boss")
            };
            foreach (VaultRoomTemplate template in Enum.GetValues(typeof(VaultRoomTemplate)))
            {
                var tier = template switch
                {
                    ForgeFoundry or FrozenGauntlet or CursedOssuary => Challenge,
                    SkyForgeOmega or LivingCanopyOmega or MotherlodeOmega => Omega,
                    _ => Common
                };
                cases.Add((new RoomData { Tier = tier, Template = template, Size = new Vector3(40, 24, 40) }, $"{tier}/{template}"));
            }

            foreach (var (room, label) in cases)
            {
                DungeonDoorData[] doors = room.Tier is Entry or Boss
                    ? new DungeonDoorData[] { null }
                    : new[]
                    {
                        null,
                        new DungeonDoorData { ChamberCenter = new Vector3(10, -6f, 26), Position = new Vector3(10, -6f, 20) },
                        new DungeonDoorData { ChamberCenter = new Vector3(10, 13f, 26), Position = new Vector3(10, 13f, 20) }
                    };

                foreach (var door in doors)
                {
                    var plan = new VaultRoomCatalog(room, door);
                    string tag = door == null ? label : $"{label} (door y={door.ChamberCenter.y})";

                    for (int i = 0; i < plan.Decks.Count; i++)
                    {
                        var a = plan.Decks[i];
                        if (a.Ramp) continue;
                        for (int j = i + 1; j < plan.Decks.Count; j++)
                        {
                            var b = plan.Decks[j];
                            if (b.Ramp || !Mathf.Approximately(a.Floor, b.Floor)) continue;
                            bool overlaps = Mathf.Min(a.Right, b.Right) - Mathf.Max(a.Left, b.Left) > 1e-3f &&
                                            Mathf.Min(a.North, b.North) - Mathf.Max(a.South, b.South) > 1e-3f;
                            Assert.False(overlaps, $"{tag}: overlapping flat decks at y={a.Floor}: [{a.Left},{a.Right}]x[{a.South},{a.North}] vs [{b.Left},{b.Right}]x[{b.South},{b.North}]");
                        }
                    }

                    for (int i = 0; i < plan.Walls.Count; i++)
                    {
                        var a = plan.Walls[i];
                        for (int j = i + 1; j < plan.Walls.Count; j++)
                        {
                            var b = plan.Walls[j];
                            float overlapX = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
                            float overlapY = Mathf.Min(a.max.y, b.max.y) - Mathf.Max(a.min.y, b.min.y);
                            float overlapZ = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
                            Assert.False(overlapX > 1e-3f && overlapY > 1e-3f && overlapZ > 1e-3f,
                                $"{tag}: overlapping walls {a} vs {b}");
                        }
                    }
                }
            }
        }
    }
}
