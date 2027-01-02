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
            Assert.AreEqual(new Vector3(16, 4, 12), layout.Rooms[0].Size);
        }

        [TestCase(512, true)]
        [TestCase(513, false)]
        public void BakedBuildingPartsRespectObjectLimitAndAllowMetadata(int count, bool accepted)
        {
            var parts = Enumerable.Range(1, count - 1).Select(index =>
                $@"{{""id"":""bld_market__part_{index}"",""kind"":""box"",""x"":3,""y"":0,""z"":0,
                    ""w"":1,""h"":1,""d"":1,""yaw"":0,""material"":""stone"",""studioTag"":{{""part"":{index}}}}}");
            string withParts = Valid.Replace(@"""material"":""stone""}]}]}",
                @"""material"":""stone""}," + string.Join(",", parts) + "]}]}");
            Assert.AreEqual(accepted, HarvestDesign.TryParse(withParts, out _, out var error), error);
            if (!accepted) StringAssert.Contains("512 objects", error);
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
    }
}
