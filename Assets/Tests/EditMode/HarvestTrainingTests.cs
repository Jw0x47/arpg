using System;
using System.IO;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Progression;
using NUnit.Framework;

namespace Ashenfall.Tests.EditMode
{
    public sealed class HarvestTrainingTests
    {
        CharacterState h;
        ItemGenerator items;

        [SetUp]
        public void Setup()
        {
            h = ProgressionService.Create("Edda");
            items = new ItemGenerator(717);
        }

        [Test]
        public void SpendingPointsAffectsResolvedStatsAndStopsAtTheBudget()
        {
            var baseline = ProgressionService.ResolveStats(h);
            Assert.False(DistrictProgress.Invest(h, -1));
            Assert.False(DistrictProgress.Invest(h, 6));
            for (int i = 0; i < 3; i++) Assert.True(DistrictProgress.Invest(h, i));
            Assert.False(DistrictProgress.Invest(h, 3));
            var trained = ProgressionService.ResolveStats(h);
            Assert.AreEqual(baseline.MaxLife + 8, trained.MaxLife);
            Assert.AreEqual(baseline.MaxMana + 8, trained.MaxMana);
            Assert.AreEqual(baseline.Evasion + 10, trained.Evasion);
            Assert.AreEqual(1, ProgressionService.GainXP(h, 100));
            Assert.True(DistrictProgress.Invest(h, 4));
            Assert.AreEqual(baseline.MaxWard + 6, ProgressionService.ResolveStats(h).MaxWard);
        }

        [TestCase(PracticeKind.Arms, 5)]
        [TestCase(PracticeKind.Spellcraft, 5)]
        [TestCase(PracticeKind.Scavenging, 10)]
        [TestCase(PracticeKind.Artifice, 3)]
        public void PromotionsAreAwardedOnlyAtMilestones(PracticeKind skill, int first)
        {
            for (int i = 1; i < first; ++i) Assert.False(DistrictProgress.Practice(h, skill));
            Assert.AreEqual(0, DistrictProgress.Rank(h, skill));
            Assert.True(DistrictProgress.Practice(h, skill));
            Assert.AreEqual(1, DistrictProgress.Rank(h, skill));
            for (int i = 0; i < 500; ++i) DistrictProgress.Practice(h, skill);
            Assert.AreEqual(4, DistrictProgress.Rank(h, skill));
            Assert.AreEqual(DistrictProgress.Goal(skill, 4), h.Practice[(int)skill]);
        }

        [Test]
        public void StudyAndPracticeBothGateRecipesAndCostsAreAtomic()
        {
            h.Gold = h.Scrap = h.ArcaneDust = h.VeiledCrystals = h.Currency[(int)CurrencyOrbId.Essence] = 1000;
            bool Make(int tier, Product product) => DistrictWorkshop.Make(h, (tier - 1) * 7 + (int)product, items);
            Assert.True(Make(1, Product.Manual));
            Assert.False(Make(1, Product.Manual));
            Assert.False(Make(2, Product.Manual));
            Assert.AreEqual(975, h.Gold);
            Assert.AreEqual(4, DistrictProgress.Available(h));
            Assert.True(Make(1, Product.Bag));
            Assert.True(Make(1, Product.Magnet));
            Assert.True(Make(2, Product.Manual));
            for (int i = 0; i < 4; ++i) Assert.True(Make(2, Product.Armor));
            Assert.AreEqual(3, DistrictWorkshop.Unlocks(h));
            int gold = h.Gold;
            Assert.True(Make(3, Product.Weapon));
            Assert.AreEqual(gold - 100, h.Gold);
            Assert.AreEqual(0, h.Currency[(int)CurrencyOrbId.Regal]);
            Assert.AreEqual(Rarity.Legendary, h.Inventory[6].Rarity);
            Assert.AreEqual(WeaponType.Axe, h.Inventory[6].Weapon);
            h.Currency[(int)CurrencyOrbId.Chaos] = h.Currency[(int)CurrencyOrbId.Exalted] = 0;
            Assert.False(Make(3, Product.Weapon));
            Assert.AreEqual(gold - 100, h.Gold);
            Assert.True(Make(3, Product.Manual));
            Assert.Greater(h.Level, 1);
        }

        [Test]
        public void FullBagDoesNotSpendMaterialsOrBlockConsumables()
        {
            while (h.Inventory.Count < h.BagCapacity()) h.Inventory.Add(items.Generate(1, Rarity.Common));
            h.Scrap = 10;
            Assert.False(DistrictWorkshop.Make(h, (int)Product.Bag, items));
            Assert.AreEqual(10, h.Scrap);
            Assert.True(DistrictWorkshop.Make(h, (int)Product.Tonic, items));
            var stats = ProgressionService.ResolveStats(h);
            Assert.False(DistrictWorkshop.Drink(h, Product.Tonic, stats));
            Assert.AreEqual(1, h.Tonics);
            h.Life = 1;
            Assert.True(DistrictWorkshop.Drink(h, Product.Tonic, stats));
            Assert.AreEqual(1 + stats.MaxLife * .4f, h.Life);
            Assert.AreEqual(0, h.Tonics);
            h.ArcaneDust = 1;
            h.Elixirs = 9;
            Assert.False(DistrictWorkshop.Make(h, (int)Product.Elixir, items));
            Assert.AreEqual(1, h.ArcaneDust);
        }

        [Test]
        public void CharacterSheetPersistsAndRejectsInvalidBalances()
        {
            string path = Path.Combine(Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR") ?? Path.GetTempPath(),
                Guid.NewGuid().ToString("N"));
            var saves = new SaveManager(path);
            var data = new SaveData { Character = h };
            try
            {
                h.Attributes = null;
                h.Practice = null;
                Assert.True(saves.Save(data), saves.LastError);
                Assert.True(DistrictProgress.Invest(h, 5));
                DistrictProgress.Practice(h, PracticeKind.Scavenging);
                h.Elixirs = 4;
                Assert.True(saves.Save(data), saves.LastError);
                h.Attributes[1] = int.MaxValue;
                Assert.False(saves.Save(data));
                var restored = saves.Load(0).Character;
                Assert.AreEqual(1, restored.Attributes[5]);
                Assert.AreEqual(1, restored.Practice[2]);
                Assert.AreEqual(4, restored.Elixirs);
            }
            finally
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
        }
    }
}
