using System;
using System.Collections.Generic;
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
                h.SalvageSpec = 3;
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
                Assert.AreEqual(3, restored.SalvageSpec);
            }
            finally
            {
                if (Directory.Exists(saves.DirectoryPath)) Directory.Delete(saves.DirectoryPath, true);
            }
        }

        // ---- Bulk salvage -------------------------------------------------------------

        static ItemData Gear(ItemGenerator g, int level, Rarity rarity) => g.Generate(level, rarity, Slot.Helm);

        static (CharacterState hero, ItemData[] items) Bag()
        {
            var h = CharacterState.Create("Smith");
            h.Level = 10;
            var g = new ItemGenerator(9);
            var locked = Gear(g, 1, Rarity.Common);
            locked.Locked = true;
            var items = new[]
            {
                Gear(g, 1, Rarity.Common), Gear(g, 12, Rarity.Common), locked,
                Gear(g, 10, Rarity.Magic), Gear(g, 2, Rarity.Rare), Gear(g, 1, Rarity.Legendary)
            };
            h.Inventory.AddRange(items);
            h.Inventory.Add(new ItemData());
            return (h, items);
        }

        [Test]
        public void BulkPreviewHonoursEveryRuleAndNeverTouchesLockedOrEmptyItems()
        {
            var (h, it) = Bag();
            var common = FieldSalvage.PreviewBulk(h, BulkSalvageRule.CommonOnly);
            CollectionAssert.AreEqual(new[] { it[0], it[1] }, common.Matches);
            Assert.AreEqual((2, 4, 0, 0), (common.Count, common.Scrap, common.Dust, common.Crystals));
            var magic = FieldSalvage.PreviewBulk(h, BulkSalvageRule.CommonAndMagic);
            Assert.AreEqual((3, 8, 1, 0), (magic.Count, magic.Scrap, magic.Dust, magic.Crystals));
            // Rare level 2: 3 Scrap, 2 Dust, 1 Crystal. Legendary and level 10+ gear are spared.
            var old = FieldSalvage.PreviewBulk(h, BulkSalvageRule.BelowLevelMinus3);
            CollectionAssert.AreEqual(new[] { it[0], it[4] }, old.Matches);
            Assert.AreEqual((2, 4, 2, 1), (old.Count, old.Scrap, old.Dust, old.Crystals));
            Assert.False(common.Matches.Contains(it[2]));
            Assert.AreEqual(0, FieldSalvage.PreviewBulk(null, BulkSalvageRule.CommonOnly).Count);
            Assert.AreEqual(7, h.Inventory.Count);
        }

        [Test]
        public void BulkExecutePaysThePreviewExactlyAndKeepsLockedGear()
        {
            var (h, it) = Bag();
            var preview = FieldSalvage.PreviewBulk(h, BulkSalvageRule.CommonAndMagic);
            Assert.True(FieldSalvage.ExecuteBulk(h, BulkSalvageRule.CommonAndMagic, out var undo));
            Assert.AreEqual((preview.Scrap, preview.Dust, preview.Crystals), (h.Scrap, h.ArcaneDust, h.VeiledCrystals));
            Assert.AreEqual((preview.Scrap, preview.Dust, preview.Crystals), (undo.ScrapAdded, undo.DustAdded, undo.CrystalsAdded));
            CollectionAssert.AreEqual(new[] { it[0], it[1], it[3] }, undo.Items);
            CollectionAssert.AreEquivalent(new[] { it[2], it[4], it[5] }, h.Inventory.FindAll(i => !ItemData.IsEmpty(i)));
            Assert.False(FieldSalvage.ExecuteBulk(h, BulkSalvageRule.CommonAndMagic, out var none));
            Assert.Null(none);
            Assert.False(FieldSalvage.ExecuteBulk(null, BulkSalvageRule.CommonOnly, out none));
            h.Scrap = int.MaxValue - 1;
            Assert.False(FieldSalvage.ExecuteBulk(h, BulkSalvageRule.BelowLevelMinus3, out none));
            Assert.AreEqual(int.MaxValue - 1, h.Scrap);
        }

        [Test]
        public void UndoRestoresExactItemsAndRefusesWhenBagIsFullOrMaterialsAreSpent()
        {
            var (h, it) = Bag();
            Assert.True(FieldSalvage.ExecuteBulk(h, BulkSalvageRule.CommonAndMagic, out var undo));
            var g = new ItemGenerator(3);
            var fillers = new List<ItemData>();
            while (h.Inventory.Count < h.BagCapacity()) { var f = Gear(g, 1, Rarity.Rare); fillers.Add(f); h.Inventory.Add(f); }
            int count = h.Inventory.Count, scrap = h.Scrap;
            Assert.False(FieldSalvage.CanUndo(h, undo));
            Assert.False(FieldSalvage.TryUndo(h, undo));
            Assert.AreEqual((count, scrap, 3), (h.Inventory.Count, h.Scrap, undo.Items.Count));
            h.Inventory.RemoveAll(fillers.Contains);
            h.Scrap -= 1;
            Assert.False(FieldSalvage.TryUndo(h, undo));
            h.Scrap += 1;
            h.Inventory.Add(undo.Items[0]); // Id clash with an item already back in the bag.
            Assert.False(FieldSalvage.TryUndo(h, undo));
            h.Inventory.Remove(undo.Items[0]);
            Assert.True(FieldSalvage.CanUndo(h, undo));
            Assert.True(FieldSalvage.TryUndo(h, undo));
            Assert.AreEqual((0, 0, 0), (h.Scrap, h.ArcaneDust, h.VeiledCrystals));
            foreach (var item in new[] { it[0], it[1], it[3] }) Assert.True(h.Inventory.Contains(item));
            Assert.False(FieldSalvage.TryUndo(h, undo));
            Assert.False(FieldSalvage.CanUndo(h, null));
        }

        // ---- Tier II specializations ----------------------------------------------------

        [Test]
        public void SpecializationNeedsTierTwoAndUpgradeDefaultsToCompactor()
        {
            var h = CharacterState.Create("Smith");
            Assert.False(FieldSalvage.SetSpecialization(h, 1));
            h.Scrap = 200;
            Assert.True(FieldSalvage.Upgrade(h));
            Assert.True(FieldSalvage.Upgrade(h));
            Assert.AreEqual(2, h.SalvageTier);
            Assert.AreEqual(FieldSalvage.Compactor, h.SalvageSpec);
            Assert.False(FieldSalvage.SetSpecialization(h, 0));
            Assert.False(FieldSalvage.SetSpecialization(h, 4));
            Assert.AreEqual(FieldSalvage.Compactor, h.SalvageSpec);
            Assert.True(FieldSalvage.SetSpecialization(h, FieldSalvage.Lens));
            Assert.AreEqual(1, FieldSalvage.SmashBonusScrap(h));
            Assert.True(FieldSalvage.SetSpecialization(h, FieldSalvage.Aludel));
            Assert.AreEqual(0, FieldSalvage.SmashBonusScrap(h));
            var fresh = CharacterState.Create("Jo");
            fresh.SalvageSpec = FieldSalvage.Lens;
            Assert.AreEqual(0, FieldSalvage.SmashBonusScrap(fresh));
        }

        [Test]
        public void FieldCompactorAddsOneScrapEveryFourthPickup()
        {
            var h = CharacterState.Create("Smith");
            h.SalvageTier = 2;
            h.SalvageSpec = FieldSalvage.Compactor;
            int gained = 0;
            for (int i = 1; i <= 8; i++)
            {
                int before = h.Scrap;
                Assert.True(FieldSalvage.Collect(h, i % 3, 2, out int scrap, out _, out _));
                Assert.AreEqual(h.Scrap - before, scrap);
                Assert.AreEqual(i % 4 == 0 ? 3 : 2, scrap, "pickup " + i);
                gained += scrap;
            }
            Assert.AreEqual(18, gained);
            Assert.AreEqual(0, h.JunkCount);
            Assert.AreEqual(0, FieldSalvage.CompactorProgress(h));
            h.Scrap = int.MaxValue - 1;
            Assert.False(FieldSalvage.Collect(h, 0, 2));
            Assert.AreEqual(0, FieldSalvage.CompactorProgress(h));
        }

        [Test]
        public void AludelDistillsDustFromGlassAndEssenceFromCloth()
        {
            var h = CharacterState.Create("Smith");
            h.SalvageTier = 2;
            h.SalvageSpec = FieldSalvage.Aludel;
            int essence() => h.Currency[(int)CurrencyOrbId.Essence];
            Assert.True(FieldSalvage.Collect(h, 2, 2));
            Assert.AreEqual((2, 0), (h.Scrap, h.ArcaneDust));
            FieldSalvage.AludelProgress(h, out int glass, out int cloth);
            Assert.AreEqual((2, 0), (glass, cloth));
            Assert.True(FieldSalvage.Collect(h, 2, 5, out int scrap, out int dust, out _));
            Assert.AreEqual((5, 2), (scrap, dust)); // 7 glass total: two vials, one left over.
            Assert.AreEqual(2, h.ArcaneDust);
            Assert.True(FieldSalvage.Collect(h, 1, 4));
            Assert.AreEqual(0, essence());
            Assert.True(FieldSalvage.Collect(h, 1, 7));
            Assert.AreEqual(2, essence()); // 11 cloth.
            Assert.True(FieldSalvage.Collect(h, 0, 9)); // Nails distill nothing.
            Assert.AreEqual((2, 2), (h.ArcaneDust, essence()));
            Assert.AreEqual(2 + 5 + 4 + 7 + 9, h.Scrap);

            // A pocket carried into tier II is distilled in the same way on upgrade.
            var old = CharacterState.Create("Old");
            old.SalvageTier = 1;
            old.SalvageSpec = FieldSalvage.Aludel;
            old.Scrap = 60;
            old.BrokenGlass = 7;
            old.TornCloth = 5;
            Assert.True(FieldSalvage.Upgrade(old));
            Assert.AreEqual((12, 2, 1), (old.Scrap, old.ArcaneDust, old.Currency[(int)CurrencyOrbId.Essence]));
        }

        [Test]
        public void AssayersLensBoostsMagicDustAndRareCrystalsForPreviewAndPayout()
        {
            var g = new ItemGenerator(77);
            var h = CharacterState.Create("Smith");
            h.SalvageTier = 2;
            h.SalvageSpec = FieldSalvage.Lens;
            var plain = CharacterState.Create("Plain");
            var magic = Gear(g, 10, Rarity.Magic);
            FieldSalvage.GearYield(plain, magic, out int baseScrap, out int baseDust, out _);
            FieldSalvage.GearYield(h, magic, out int scrap, out int dust, out int crystals);
            Assert.AreEqual((baseScrap, baseDust + 1, 0), (scrap, dust, crystals));
            FieldSalvage.GearYield(h, Gear(g, 10, Rarity.Common), out _, out dust, out _);
            Assert.AreEqual(0, dust);
            var legend = Gear(g, 10, Rarity.Legendary);
            FieldSalvage.GearYield(plain, legend, out _, out int plainDust, out _);
            FieldSalvage.GearYield(h, legend, out _, out dust, out _);
            Assert.AreEqual(plainDust + plainDust / 2, dust); // +50%
            ItemData lucky = null, unlucky = null;
            for (int i = 0; i < 300 && (lucky == null || unlucky == null); i++)
            {
                var rare = Gear(g, 10, Rarity.Rare);
                FieldSalvage.GearYield(h, rare, out _, out _, out int c);
                if (c == 2) lucky ??= rare; else unlucky ??= rare;
                Assert.That(c, Is.InRange(1, 2));
            }
            Assert.NotNull(lucky);
            Assert.NotNull(unlucky);
            FieldSalvage.LensBonus(h, lucky, out int bonusDust, out int bonusCrystals);
            Assert.AreEqual((1, 1), (bonusDust, bonusCrystals));
            h.Inventory.AddRange(new[] { magic, lucky, unlucky });
            var preview = FieldSalvage.PreviewBulk(h, BulkSalvageRule.BelowLevelMinus3);
            Assert.AreEqual(0, preview.Count); // Level 1 hero: nothing is stale yet.
            h.Level = 20;
            preview = FieldSalvage.PreviewBulk(h, BulkSalvageRule.BelowLevelMinus3);
            Assert.AreEqual(3, preview.Count);
            Assert.True(FieldSalvage.ExecuteBulk(h, BulkSalvageRule.BelowLevelMinus3, out var undo));
            Assert.AreEqual((preview.Scrap, preview.Dust, preview.Crystals), (h.Scrap, h.ArcaneDust, h.VeiledCrystals));
            Assert.AreEqual(3, h.VeiledCrystals); // Rare base 1 each, plus the lucky bonus.
            Assert.True(FieldSalvage.TryUndo(h, undo));
            Assert.AreEqual((0, 0, 0), (h.Scrap, h.ArcaneDust, h.VeiledCrystals));
        }
    }
}
