using System.Linq;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public sealed class HarvestDesignTests
    {
        const string Valid = @"{""version"":1,""id"":""harvest"",""name"":""Harvest"",""start"":""market"",
            ""palette"":[],""rooms"":[{""id"":""market"",""name"":""Market"",""kind"":""plaza"",
            ""width"":16,""depth"":12,""ground"":""grass"",""exits"":[],""objects"":[
            {""id"":""arrival"",""kind"":""spawn"",""x"":0,""y"":0,""z"":0,""w"":1,""h"":1,""d"":1,
            ""yaw"":0,""material"":""stone""}]}]}";

        [Test]
        public void ValidMinimalDesignBuildsLayout()
        {
            Assert.True(HarvestDesign.TryParse(Valid, out var design, out var error), error);
            var layout = design.CreateLayout(7);
            Assert.AreEqual(7, layout.Seed);
            Assert.AreEqual(Vector3.zero, layout.PlayerSpawn);
            Assert.AreEqual(new Vector3(16, 18, 12), layout.Rooms[0].Size);
        }

        [TestCase(1024, true)]
        [TestCase(1025, false)]
        public void BakedBuildingPartsRespectObjectLimitAndAllowMetadata(int count, bool accepted)
        {
            var parts = Enumerable.Range(1, count - 1).Select(index =>
                $@"{{""id"":""bld_market__part_{index}"",""kind"":""box"",""x"":3,""y"":0,""z"":0,
                    ""w"":1,""h"":1,""d"":1,""yaw"":0,""material"":""stone"",""studioTag"":{{""part"":{index}}}}}");
            string withParts = Valid.Replace(@"""material"":""stone""}]}]}",
                @"""material"":""stone""}," + string.Join(",", parts) + "]}]}");
            Assert.AreEqual(accepted, HarvestDesign.TryParse(withParts, out _, out var error), error);
            if (!accepted) StringAssert.Contains("1024 objects", error);
        }

        [TestCase(@"""yaw"":0,", "")]
        [TestCase(@"""start"":""market""", @"""start"":""nowhere""")]
        [TestCase(@"""x"":0", @"""x"":900")]
        [TestCase(@"""y"":0", @"""y"":1")]
        [TestCase(@"""grass""", @"""unknown""")]
        [TestCase(@"""exits"":[]", @"""exits"":[{""side"":""N"",""offset"":0,""width"":3,""to"":""missing""}]")]
        [TestCase(@"""palette"":[]", @"""palette"":[null]")]
        public void InvalidDataReturnsErrorWithoutLayout(string original, string replacement)
        {
            Assert.False(HarvestDesign.TryParse(Valid.Replace(original, replacement), out var design, out var error));
            Assert.IsNull(design);
            Assert.IsNotEmpty(error);
        }

        static string Objects(string extra) => Valid.Replace(@"""material"":""stone""}]}]}",
            @"""material"":""stone""}," + extra + "]}]}");

        static string Marker(string id, string kind, string extra = "", float x = 3, float y = 0) =>
            $@"{{""id"":""{id}"",""kind"":""{kind}"",""x"":{x},""y"":{y},""z"":2,""w"":1,""h"":1.8,""d"":1,""yaw"":0,""material"":""stone""{extra}}}";

        [Test]
        public void InactiveBeaconsAndEnemiesAreAllowedAndSkippedByTheLayout()
        {
            string json = Objects(string.Join(",",
                Marker("lantern", "objective", @",""inactive"":true"),
                Marker("beacon", "objective", "", 4),
                Marker("guard_0", "enemy", @",""inactive"":true", 5),
                Marker("guard_1", "enemy", "", 6),
                Marker("ranged_0", "enemy", "", 7, 2.34f)));
            Assert.True(HarvestDesign.TryParse(json, out var design, out var error), error);
            Assert.AreEqual(1, design.ObjectiveCount);
            CollectionAssert.AreEqual(new[] { "Market" }, design.BeaconRoomNames);
            Assert.IsNull(design.KeeperRoomName);
            var layout = design.CreateLayout(7);
            Assert.AreEqual(2, layout.Spawns.Count);
            var guard = (HarvestSpawnData)layout.Spawns[0];
            Assert.AreEqual("guard", guard.Role);
            Assert.AreEqual("guard_1", guard.Marker);
            var perch = (HarvestSpawnData)layout.Spawns[1];
            Assert.AreEqual("ranged", perch.Role);
            Assert.AreEqual(2.34f, perch.Position.y, 1e-4f);
        }

        [Test]
        public void ActiveKeeperMarkerBecomesTheBossAndNamesItsRoom()
        {
            Assert.True(HarvestDesign.TryParse(Objects(Marker("keeper", "enemy") + "," + Marker("guard_0", "enemy", "", 5)),
                out var design, out var error), error);
            Assert.AreEqual("Market", design.KeeperRoomName);
            var keeper = (HarvestSpawnData)design.CreateLayout(7).Spawns.Single(s => ((HarvestSpawnData)s).Role == "keeper");
            Assert.AreEqual(Ashenfall.Core.MonsterRank.Boss, keeper.Rank);
        }

        [Test]
        public void PatrolMarkersReceiveTheirAuthoredLoop()
        {
            string enemy = Marker("patrol_0", "enemy", "", 2);
            string json = Objects(enemy).Replace(@"""exits"":[]", @"""encounters"":[{""id"":""rounds"",""kind"":""patrol"",""slots"":[{""marker"":""patrol_0"",""role"":""melee""}]," +
                @"""route"":[{""x"":2,""z"":2},{""x"":6,""z"":2},{""x"":6,""z"":-2}]}],""exits"":[]");
            Assert.True(HarvestDesign.TryParse(json, out var design, out var error), error);
            var patrol = (HarvestSpawnData)design.CreateLayout(7).Spawns.Single();
            Assert.AreEqual("patrol", patrol.Role);
            Assert.AreEqual(3, patrol.Route.Length);
            Assert.AreEqual(new Vector3(6, 0, -2), patrol.Route[2]);
        }

        [Test]
        public void OnlyRewardsBeaconsAndEnemiesMayBeInactive()
        {
            string plain = Objects(Marker("crate", "box", @",""inactive"":true"));
            Assert.False(HarvestDesign.TryParse(plain, out _, out var error));
            StringAssert.Contains("inactive", error);
        }

        [Test]
        public void ElevationPitAndBuildStampValidateCleanly()
        {
            string elevated = Valid.Replace(@"""width"":16", @"""elevation"":3.12,""pit"":{""x"":0,""z"":0,""w"":6,""d"":4,""depth"":2.34,""material"":""stone""},""width"":16");
            Assert.True(HarvestDesign.TryParse(elevated, out var design, out var error), error);
            Assert.AreEqual(3.12f, design.CreateLayout(7).Rooms[0].Center.y, 1e-4f);

            string badPit = Valid.Replace(@"""width"":16", @"""pit"":{""x"":6,""z"":0,""w"":8,""d"":4,""depth"":2.34,""material"":""stone""},""width"":16");
            Assert.False(HarvestDesign.TryParse(badPit, out _, out var pitError));
            StringAssert.Contains("pit", pitError);

            StringAssert.StartsWith("v0.2.0   /   AF-", Ashenfall.Core.BuildStamp.DisplayId);
            Assert.AreNotEqual("v0.1.2   /   AF-0102", Ashenfall.Core.BuildStamp.DisplayId);
        }
    }
}
