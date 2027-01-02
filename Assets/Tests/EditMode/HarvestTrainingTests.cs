using System;
using System.IO;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Presentation;
using Ashenfall.Progression;
using NUnit.Framework;
using UnityEngine;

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
            for (int i = 0; i < 6; i++) h.FactionSeals[i] = 1000;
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

        // ---- Faction seals & signature crafts ---------------------------------------------

        void Rich(int seals = 5)
        {
            h.Gold = h.Scrap = h.ArcaneDust = h.VeiledCrystals = h.Currency[(int)CurrencyOrbId.Essence] = 1000;
            for (int i = 0; i < 6; i++) h.FactionSeals[i] = seals;
        }

        void Unlock(int manuals)
        {
            h.Manuals = manuals;
            h.Practice[(int)PracticeKind.Artifice] = DistrictProgress.Goal(PracticeKind.Artifice, manuals);
        }

        [Test]
        public void TierOneStaysSealFreeWhileUpperTiersAndSignaturesNeedThem()
        {
            Assert.AreEqual(27, DistrictWorkshop.Recipes.Count);
            var signatures = new System.Collections.Generic.HashSet<int>();
            foreach (var r in DistrictWorkshop.Recipes)
            {
                if (r.Tier == 1) Assert.AreEqual((-1, 0), (r.SealFaction, r.Seals), r.Name);
                else
                {
                    Assert.That(r.SealFaction, Is.InRange(0, 5), r.Name);
                    Assert.AreEqual(r.Tier == 2 ? 1 : r.Tier == 3 ? 2 : 3, r.Seals, r.Name);
                }
                if (r.IsSignature) { Assert.AreEqual(4, r.Tier); signatures.Add(r.SealFaction); }
            }
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5 }, signatures);
            for (int i = 21; i < 27; i++) Assert.AreEqual(i - 21, DistrictWorkshop.Recipes[i].SealFaction);
            Assert.AreEqual("Harvest Seal", FactionSealCatalog.Name(0));
            Assert.AreEqual("Forge Stamp", FactionSealCatalog.Name(1));
            Assert.AreEqual("Vanguard Crest", FactionSealCatalog.Name(2));
            Assert.AreEqual("Merchant Writ", FactionSealCatalog.Name(3));
            Assert.AreEqual("Arcana Sigil", FactionSealCatalog.Name(4));
            Assert.AreEqual("Divine Votive", FactionSealCatalog.Name(5));
            Assert.AreEqual("Source: Forge treasuries & landmarks", FactionSealCatalog.Provenance(1));
            Assert.AreEqual(3, FactionSealCatalog.Index("merchant"));
            Assert.AreEqual(0, FactionSealCatalog.Index(null));
            Assert.AreEqual(-1, FactionSealCatalog.Index("goblin"));
            Assert.True(FactionSealCatalog.TryParseKind("seal_4", out int f) && f == 4);
            Assert.False(FactionSealCatalog.TryParseKind("seal_6", out _));
            Assert.False(FactionSealCatalog.TryParseKind("gold", out _));
        }

        [Test]
        public void SealsAreCollectedBankedAndSpentExactly()
        {
            Assert.False(DistrictProgress.AddSeals(h, 6, 1));
            Assert.False(DistrictProgress.AddSeals(h, 0, 0));
            Assert.True(DistrictProgress.AddSeals(h, 3, 2));
            Assert.AreEqual(2, DistrictProgress.Seals(h, 3));
            Assert.AreEqual(2, DistrictProgress.TotalSeals(h));
            h.FactionSeals[3] = int.MaxValue;
            Assert.False(DistrictProgress.AddSeals(h, 3, 1));
            h.FactionSeals[3] = 2;
            // Unextracted seals roll back with the departure checkpoint; extracted seals persist.
            var departure = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { Character = h }));
            Assert.True(DistrictProgress.AddSeals(h, 1, 4));
            Assert.AreEqual(0, departure.Character.FactionSeals[1]);
            Assert.AreEqual(2, departure.Character.FactionSeals[3]);
            var extracted = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(new SaveData { Character = h }));
            Assert.AreEqual(4, extracted.Character.FactionSeals[1]);

            Rich(0);
            Unlock(2);
            int bag = 7; // Tier II merchant's pack needs one Merchant Writ.
            Assert.AreEqual("Need 1 Merchant Writ", DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[bag]));
            Assert.False(DistrictWorkshop.Make(h, bag, items));
            Assert.AreEqual(1000, h.Scrap);
            h.FactionSeals[1] = 9; // The wrong city-state cannot stand in.
            Assert.False(DistrictWorkshop.Make(h, bag, items));
            h.FactionSeals[3] = 1;
            Assert.True(DistrictWorkshop.Make(h, bag, items));
            Assert.AreEqual((0, 9, 988), (h.FactionSeals[3], h.FactionSeals[1], h.Scrap));
            int crafts = 0;
            DistrictWorkshop.Crafted += (hero, recipe) => { if (hero == h) crafts++; };
            Assert.True(DistrictWorkshop.Make(h, 0, items));
            Assert.AreEqual(1, crafts);
            Assert.False(DistrictWorkshop.Make(h, bag, items));
            Assert.AreEqual(1, crafts);
        }

        [Test]
        public void EverySignatureCraftBuildsItsFactionLegendaryAndSpendsThreeSeals()
        {
            Rich();
            Unlock(2);
            Assert.AreEqual(3, DistrictWorkshop.Unlocks(h));
            (Slot slot, LegendaryPower power, StatId stat)[] expected =
            {
                (Slot.Bag, LegendaryPower.FlaskOnCrit, StatId.CooldownRecoveryPercent),
                (Slot.Chest, LegendaryPower.Thorns, StatId.Armor),
                (Slot.OffHand, LegendaryPower.ShockOnBlock, StatId.BlockChance),
                (Slot.Magnet, LegendaryPower.ManaOnKill, StatId.PlunderBonusPercent),
                (Slot.MainHand, LegendaryPower.EchoOnCast, StatId.SpellDamagePercent),
                (Slot.Amulet, LegendaryPower.WardOnHit, StatId.MaxWard)
            };
            for (int faction = 0; faction < 6; faction++)
            {
                int index = 21 + faction;
                Assert.Null(DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[index]), faction.ToString());
                int gold = h.Gold;
                Assert.True(DistrictWorkshop.Make(h, index, items), faction.ToString());
                var item = h.Inventory[h.Inventory.Count - 1];
                var (slot, power, stat) = expected[faction];
                Assert.AreEqual(Rarity.Legendary, item.Rarity);
                Assert.AreEqual(slot, item.Slot);
                CollectionAssert.Contains(item.Powers, power);
                Assert.True(item.Affixes.Exists(a => a.Stat == stat && a.Value > 0), faction + " " + stat);
                Assert.GreaterOrEqual(item.Level, 18);
                Assert.AreEqual(2, h.FactionSeals[faction]);
                Assert.AreEqual(gold - DistrictWorkshop.Recipes[index].Gold, h.Gold);
                for (int other = 0; other < 6; other++)
                    if (other > faction) Assert.AreEqual(5, h.FactionSeals[other]);
            }
            Assert.AreEqual(WeaponType.HeaterShield, h.Inventory[2].Weapon);
            Assert.AreEqual(WeaponType.Wand, h.Inventory[4].Weapon);
            Assert.AreEqual((3, 3), (h.Tonics, h.Elixirs));
            Assert.AreEqual(6, h.Inventory.Count);
            Assert.AreEqual("Need 3 Forge Stamp", DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[22]));
            Assert.False(DistrictWorkshop.Make(h, 22, items));
            Assert.AreEqual(2, h.FactionSeals[1]);
        }

        [Test]
        public void SignatureCraftsNeedTierThreeAccessAndRoom()
        {
            Rich();
            Assert.That(DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[22]), Does.Contain("Artifice II"));
            Assert.False(DistrictWorkshop.Make(h, 22, items));
            Unlock(2);
            h.Tonics = 7;
            Assert.AreEqual("Batch exceeds the limit of 9", DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[21]));
            Assert.Null(DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[22]));
            while (h.Inventory.Count < h.BagCapacity()) h.Inventory.Add(items.Generate(1, Rarity.Common));
            Assert.AreEqual("Free a gear slot", DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[22]));
            Assert.False(DistrictWorkshop.Make(h, 22, items));
            Assert.AreEqual(5, h.FactionSeals[1]);
            h.IsDead = true;
            Assert.AreEqual("Cannot craft while defeated", DistrictWorkshop.Blocked(h, DistrictWorkshop.Recipes[22]));
        }

        // ---- Harvest audio -------------------------------------------------------------------

        [Test]
        public void HarvestCuesSynthesizeDistinctAudibleNonClippingWaveforms()
        {
            var cues = new[] { Cue.BeaconAttune, Cue.ArchBank, Cue.SalvageCrunch, Cue.WorkshopCraft, Cue.ClockWarning };
            var waves = new float[cues.Length][];
            for (int i = 0; i < cues.Length; i++)
            {
                var clip = ProceduralAudioLibrary.Sound(cues[i]);
                try
                {
                    Assert.AreEqual(cues[i].ToString(), clip.name);
                    Assert.Greater(clip.samples, 8000, cues[i].ToString());
                }
                finally { UnityEngine.Object.DestroyImmediate(clip); }
                waves[i] = ProceduralAudioLibrary.HarvestSamples(cues[i]);
                Assert.AreEqual(waves[i].Length, ProceduralAudioLibrary.HarvestSamples(cues[i]).Length);
                float peak = 0, energy = 0;
                foreach (float sample in waves[i])
                {
                    Assert.False(float.IsNaN(sample));
                    peak = Mathf.Max(peak, Mathf.Abs(sample));
                    energy += sample * sample;
                }
                Assert.That(peak, Is.InRange(.25f, .9f), cues[i] + " peak");
                Assert.Greater(Mathf.Sqrt(energy / waves[i].Length), .01f, cues[i] + " rms");
                Assert.Less(Mathf.Abs(waves[i][waves[i].Length - 1]), .01f, cues[i] + " ends softly");
            }
            for (int a = 0; a < cues.Length; a++)
            for (int b = a + 1; b < cues.Length; b++)
            {
                float difference = 0;
                for (int i = 0; i < Mathf.Min(waves[a].Length, waves[b].Length); i++) difference += Mathf.Abs(waves[a][i] - waves[b][i]);
                Assert.Greater(difference, 50f, cues[a] + " vs " + cues[b]);
            }
        }
    }
}
