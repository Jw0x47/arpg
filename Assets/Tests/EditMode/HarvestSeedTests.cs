using System;
using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public sealed class HarvestSeedTests
    {
        [Test]
        public void TwoHundredExpeditionsHaveConnectedDistrictsVariedBeaconsAndOneKeeper()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var saved, out var error), error);
            var streets = new HashSet<string>();
            var eastNeighbors = new HashSet<string>();
            var keepers = new HashSet<string>();
            var circuits = new HashSet<string>();
            var middleIds = new HashSet<string> { "Aqueduct Crossing", "Forest Clearing", "Ruined Sluice", "Flooded Courtyard" };
            var northernNames = new HashSet<string>(middleIds) { "Market Square", "City Gate", "Abandoned Checkpoint", "Ancient Reservoir" };

            for (int i = 0; i < 200; i++)
            {
                int seed = SaveData.NormalizeSeed(unchecked(i * 1580030173 + 1));
                var design = saved.ForSeed(seed);
                var layout = design.CreateLayout(design.Seed);
                Assert.AreEqual(18, layout.Rooms.Count, $"seed {seed}");
                Assert.AreEqual(4, design.ObjectiveCount, $"seed {seed}");
                Assert.AreEqual(4, design.BeaconRoomNames.Length, $"seed {seed}");
                Assert.GreaterOrEqual(design.BeaconRoomNames.Count(n => northernNames.Contains(n)), 2, $"seed {seed}");
                Assert.IsFalse(string.IsNullOrEmpty(design.KeeperRoomName), $"seed {seed}");
                Assert.Greater(design.ActiveSources, 80, $"seed {seed}");

                var reached = new HashSet<int> { design.Start };
                for (int step = 0; step < layout.Rooms.Count; step++)
                {
                    int previous = reached.Count;
                    foreach (var link in layout.Connections)
                    {
                        if (reached.Contains(link.From)) reached.Add(link.To);
                        if (reached.Contains(link.To)) reached.Add(link.From);
                    }
                    if (reached.Count == previous) break;
                }
                Assert.AreEqual(layout.Rooms.Count, reached.Count, $"seed {seed}");

                Assert.AreEqual(1, layout.Spawns.Count(s => s.Rank == MonsterRank.Boss), $"seed {seed}");
                int keeperIdx = Array.IndexOf(design.RoomNames, design.KeeperRoomName);
                Assert.GreaterOrEqual(keeperIdx, 0, $"seed {seed}");
                var keeperRoom = layout.Rooms[keeperIdx];
                Assert.AreEqual(1, layout.Spawns.Count(s => s.Rank == MonsterRank.Boss &&
                    Mathf.Abs(s.Position.x - keeperRoom.Center.x) <= keeperRoom.Size.x * .5f &&
                    Mathf.Abs(s.Position.z - keeperRoom.Center.z) <= keeperRoom.Size.z * .5f), $"seed {seed}");

                var south = layout.Connections.Single(c => c.From == design.Start && c.Start.z < 0 && c.PassageAlongZ);
                var east = layout.Connections.Single(c => c.From == design.Start && c.Start.x > 0 && !c.PassageAlongZ);
                streets.Add(design.RoomNames[south.To]);
                eastNeighbors.Add(design.RoomNames[east.To]);
                keepers.Add(design.KeeperRoomName);
                circuits.Add(string.Join("|", design.BeaconRoomNames));
            }
            Assert.AreEqual(10, streets.Count, "Expected all 10 southern streets to appear beside Market.");
            Assert.GreaterOrEqual(eastNeighbors.Count, 3, "Expected northern middle rooms to permute across seeds.");
            Assert.GreaterOrEqual(keepers.Count, 3, "Expected Keeper arena to vary across citadel rooms.");
            Assert.Greater(circuits.Count, 10, "Expected beacon circuits to vary meaningfully across seeds.");
        }

        // Companion cases in studio/tests/districts.test.js.
        [TestCase(1, "Silk Exchange", 169, "Flooded Courtyard", "Market Square|Abandoned Checkpoint|Ancient Reservoir|Astral Walk", 61)]
        [TestCase(2, "Silk Exchange", 176, "Ancient Reservoir", "Market Square|Aqueduct Crossing|Flooded Courtyard|Bell Garden", 64)]
        [TestCase(42, "Muster Court", 171, "Flooded Courtyard", "Market Square|Forest Clearing|Ruined Sluice|Flooded Courtyard", 55)]
        [TestCase(719, "Customs Quay", 173, "Ancient Reservoir", "Forest Clearing|Abandoned Checkpoint|Ruined Sluice|Flooded Courtyard", 58)]
        [TestCase(104729, "Quenching Yard", 171, "Ancient Reservoir", "Aqueduct Crossing|Abandoned Checkpoint|Flooded Courtyard|Ancient Reservoir", 49)]
        [TestCase(int.MaxValue, "Bell Garden", 169, "Processional Way", "Ruined Sluice|Flooded Courtyard|Ancient Reservoir|Kiln Row", 64)]
        public void MatchesStudioRouteAndLoot(int seed, string south, int sources, string keeper, string beacons, int foes)
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var saved, out var error), error);
            var design = saved.ForSeed(seed);
            var layout = design.CreateLayout(seed);
            var crossed = layout.Connections.Single(c => c.From == design.Start && c.Start.z < 0 && c.PassageAlongZ);
            Assert.AreEqual(south, design.RoomNames[crossed.To]);
            Assert.AreEqual(sources, design.ActiveSources);
            Assert.AreEqual(keeper, design.KeeperRoomName);
            CollectionAssert.AreEqual(beacons.Split('|'), design.BeaconRoomNames);
            Assert.AreEqual(foes, layout.Spawns.Count);
            Assert.AreEqual(saved.ObjectiveCount, design.ObjectiveCount);
            var restored = design.ForSeed(saved.Seed);
            Assert.AreEqual(saved.ActiveSources, restored.ActiveSources);
            CollectionAssert.AreEqual(saved.CreateLayout(1).Rooms.Select(r => r.Center), restored.CreateLayout(1).Rooms.Select(r => r.Center));
        }

        [Test]
        public void RoomSpawnsHaveClearanceAndTemplatesSpanSixFamilies()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var saved, out var error), error);
            Assert.GreaterOrEqual(System.Text.RegularExpressions.Regex.Matches(asset.text, "\"shell\"\\s*:").Count, 28);
            var families = new HashSet<string>(saved.RoomFactions);
            foreach (var f in new[] { "harvest", "forge", "vanguard", "merchant", "arcana", "divine" })
                Assert.IsTrue(families.Contains(f), $"Missing faction {f}");

            foreach (int seed in new[] { 1, 2, 42, 719 })
            {
                var design = saved.ForSeed(seed);
                var layout = design.CreateLayout(seed);
                float span = layout.Rooms.Max(r => r.Center.y) - layout.Rooms.Min(r => r.Center.y);
                Assert.GreaterOrEqual(span, 12f, $"seed {seed} elevation span");
                foreach (var link in layout.Connections)
                {
                    Assert.GreaterOrEqual(link.PassageWidth, 2f);
                    Assert.AreNotEqual(link.From, link.To);
                }
                foreach (var spawn in layout.Spawns)
                {
                    float roomY = layout.Rooms[((HarvestSpawnData)spawn).Room].Center.y;
                    Assert.GreaterOrEqual(spawn.Position.y, roomY - 2.5f);
                }
            }
        }
    }
}
