using System.Linq;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public sealed class HarvestSeedTests
    {
        [Test]
        public void ThousandExpeditionsHaveConnectedDistrictsBeaconsAndOneKeeper()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var saved, out var error), error);
            var streets = new System.Collections.Generic.HashSet<string>();
            for (int i=0; i<1000; i++)
            {
                int seed = unchecked(i * 1580030173 + 1);
                var design = saved.ForSeed(seed);
                var layout = design.CreateLayout(design.Seed);
                Assert.AreEqual(18, layout.Rooms.Count, $"seed {seed}");
                Assert.AreEqual(4, design.ObjectiveCount);
                Assert.Greater(design.ActiveSources, 80);
                var reached = new System.Collections.Generic.HashSet<int> { design.Start };
                for (int step=0; step<layout.Rooms.Count; step++)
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
                int reservoir = System.Array.IndexOf(design.RoomNames,"Ancient Reservoir");
                var room = layout.Rooms[reservoir];
                Assert.AreEqual(1,layout.Spawns.Count(spawn =>
                    Mathf.Abs(spawn.Position.x-room.Center.x) <= room.Size.x*.5f &&
                    Mathf.Abs(spawn.Position.z-room.Center.z) <= room.Size.z*.5f));
                var south = layout.Connections.Single(c => c.From == design.Start && c.Start.z < 0 && c.PassageAlongZ);
                streets.Add(design.RoomNames[south.To]);
            }
            Assert.AreEqual(10,streets.Count);
        }

        // Companion cases in Studio/tests/districts.test.js.
        [TestCase(1, "Silk Exchange", 123)]
        [TestCase(2, "Muster Court", 116)]
        [TestCase(42, "Astral Walk", 129)]
        [TestCase(719, "Muster Court", 123)]
        [TestCase(int.MaxValue, "Ink Cloister", 126)]
        public void MatchesStudioRouteAndLoot(int seed, string south, int sources)
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var saved, out var error), error);
            var design = saved.ForSeed(seed);
            var layout = design.CreateLayout(seed);
            var crossed = layout.Connections.Single(c => c.From == design.Start && c.Start.z < 0 && c.PassageAlongZ);
            Assert.AreEqual(south, design.RoomNames[crossed.To]);
            Assert.AreEqual(sources, design.ActiveSources);
            Assert.AreEqual(saved.ObjectiveCount, design.ObjectiveCount);
            var restored = design.ForSeed(saved.Seed);
            Assert.AreEqual(saved.ActiveSources, restored.ActiveSources);
            Assert.AreEqual(saved.CreateLayout(1).Rooms.Select(r => r.Center), restored.CreateLayout(1).Rooms.Select(r => r.Center));
        }
    }
}
