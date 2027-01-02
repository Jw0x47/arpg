using System;
using System.IO;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Progression;
using NUnit.Framework;

namespace Ashenfall.Tests.EditMode
{
    public sealed class HarvestSalvageTests
    {
        [Test]
        public void FullPocketRejectsWholeStackAndSmallerBag()
        {
            var h = CharacterState.Create("Smith");
            Assert.False(FieldSalvage.Collect(h, 3, 1));
            Assert.False(FieldSalvage.Collect(h, 1, -1));
            Assert.True(FieldSalvage.Collect(h, 0, 19));
            Assert.False(FieldSalvage.Collect(h, 0, 2));
            Assert.AreEqual(19, h.BentNails);
            var generator = new ItemGenerator(2);
            h.Inventory.Add(generator.Generate(40, Rarity.Magic, Slot.Bag));
            Assert.True(InventoryService.TryEquip(h, 0));
            Assert.True(FieldSalvage.Collect(h, 1, h.BagCapacity() - 19));
            Assert.AreEqual(h.BagCapacity(), h.JunkCount);
            Assert.False(InventoryService.TryUnequip(h, Slot.Bag));
            h.Inventory.Add(generator.Generate(1, Rarity.Common, Slot.Bag));
            Assert.False(InventoryService.TryEquip(h, 0));
            Assert.True(FieldSalvage.Recycle(h));
            Assert.True(InventoryService.TryEquip(h, 0));
        }

        [Test]
        public void UpgradePaysOnceAndProcessesExistingAndNewJunk()
        {
            var h = CharacterState.Create("Smith");
            Assert.False(FieldSalvage.Upgrade(h));
            Assert.True(FieldSalvage.Collect(h, 0, 20));
            Assert.True(FieldSalvage.Recycle(h));
            Assert.False(FieldSalvage.Recycle(h));
            Assert.True(FieldSalvage.Upgrade(h));
            Assert.AreEqual(0, h.Scrap);
            Assert.AreEqual(1, h.SalvageTier);
            Assert.True(FieldSalvage.Collect(h, 1, 5));
            h.Scrap = 60;
            Assert.True(FieldSalvage.Upgrade(h));
            Assert.AreEqual(2, h.SalvageTier);
            Assert.AreEqual(0, h.JunkCount);
            Assert.True(FieldSalvage.Collect(h, 2, 25));
            Assert.AreEqual(30, h.Scrap);
            Assert.False(FieldSalvage.Upgrade(h));
            h.Scrap = int.MaxValue;
            Assert.False(FieldSalvage.Collect(h, 2, 1));
        }

        [Test]
        public void RoundTripAndRejectMalformedPocketWithoutOverwritingSave()
        {
            var root = Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR") ?? Path.GetTempPath();
            var saves = new SaveManager(Path.Combine(root, Guid.NewGuid().ToString("N")));
            try
            {
                var h = ProgressionService.Create("Smith");
                var data = new SaveData { Character = h, Seed = 43 };
                h.SalvageTier = 1;
                h.BrokenGlass = 9;
                Assert.True(saves.Save(data), saves.LastError);
                h.BentNails = int.MaxValue;
                Assert.False(saves.Save(data));
                h.BentNails = 0;
                h.SalvageTier = -1;
                Assert.False(saves.Save(data));
                var restored = saves.Load(0).Character;
                Assert.AreEqual(9, restored.BrokenGlass);
                Assert.AreEqual(1, restored.SalvageTier);
            }
            finally
            {
                if (Directory.Exists(saves.DirectoryPath)) Directory.Delete(saves.DirectoryPath, true);
            }
        }
    }
}
