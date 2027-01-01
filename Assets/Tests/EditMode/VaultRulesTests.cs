using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ashenfall.Combat;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Progression;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public class VaultRulesTests
    {
        [Test]
        public void UiHasNoPivotRotationsEvenOutsideTheMap()
        {
            string[] files = Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts/UI"), "*.cs", SearchOption.AllDirectories);
            Assert.IsNotEmpty(files);
            foreach (string file in files)
                StringAssert.DoesNotContain("RotateAroundPivot", File.ReadAllText(file), file);
        }

        [TestCase(-5f, 1f, 1f)]
        [TestCase(0f, 1f, 1f)]
        [TestCase(6.5f, 1.375f, 1.225f)]
        [TestCase(13f, 1.75f, 1.45f)]
        [TestCase(26f, 1.75f, 1.45f)]
        public void PlungeScalesEveryDamageChannelAndRadiusOnly(float drop, float damage, float radius)
        {
            var slam = SkillCatalog.Base(SkillId.LeapSlam);
            slam.Fire = 3;
            slam.Cold = 5;
            slam.Lightning = 7;
            slam.Chaos = 9;
            var scaled = CombatEngine.ScalePlunge(slam, drop);
            Assert.AreEqual(slam.Damage * damage, scaled.Damage, .0001);
            Assert.AreEqual(3 * damage, scaled.Fire, .0001);
            Assert.AreEqual(5 * damage, scaled.Cold, .0001);
            Assert.AreEqual(7 * damage, scaled.Lightning, .0001);
            Assert.AreEqual(9 * damage, scaled.Chaos, .0001);
            Assert.AreEqual(slam.Radius * radius, scaled.Radius, .0001);
            Assert.AreEqual(slam.Cost, scaled.Cost);
            Assert.AreEqual(slam.Cooldown, scaled.Cooldown);
        }

        [Test]
        public void AllHandsAreClassifiedAndDualWieldIsRetained()
        {
            var types = Enum.GetValues(typeof(WeaponType)).Cast<WeaponType>();
            CollectionAssert.AreEquivalent(new[] { WeaponType.Greatsword, WeaponType.Warhammer, WeaponType.Staff },
                types.Where(w => w.IsTwoHanded()));
            var hero = ProgressionService.Create(Class.Vanguard, "Sable");
            var dagger = new ItemGenerator(41).Generate(1, Rarity.Common, Slot.OffHand);
            dagger.Weapon = WeaponType.Dagger;
            hero.Inventory.Add(dagger);
            Assert.True(InventoryService.TryEquip(hero, hero.Inventory.Count - 1));
            InventoryService.ResolveHands(hero);
            Assert.AreSame(dagger, hero.Equipment[(int)Slot.OffHand]);
            Assert.IsEmpty(hero.PendingItems);
        }

        [TestCase(WeaponType.Greatsword)]
        [TestCase(WeaponType.Warhammer)]
        [TestCase(WeaponType.Staff)]
        public void FullBagSwapReservesShieldExactlyOnceAndRejectsReequip(WeaponType weapon)
        {
            var hero = ProgressionService.Create(Class.Vanguard, "Oak");
            var items = new ItemGenerator(103);
            var shield = hero.Equipment[(int)Slot.OffHand];
            var axe = hero.Equipment[(int)Slot.MainHand];
            var main = items.Generate(1, Rarity.Common, Slot.MainHand);
            main.Weapon = weapon;
            while (hero.Inventory.Count < GameLimits.BagSize - 1)
                hero.Inventory.Add(items.Generate(1, Rarity.Common));
            hero.Inventory.Add(main);
            Assert.True(InventoryService.TryEquip(hero, hero.Inventory.Count - 1));
            Assert.AreSame(axe, hero.Inventory.Last());
            Assert.AreSame(main, hero.Equipment[(int)Slot.MainHand]);
            Assert.True(ItemData.IsEmpty(hero.Equipment[(int)Slot.OffHand]));
            InventoryService.ResolveHands(hero);
            Assert.AreSame(shield, hero.PendingItems.Single());
            Assert.False(InventoryService.DeliverPending(hero));
            hero.Inventory.RemoveAt(0);
            Assert.False(InventoryService.TryAdd(hero, shield));
            Assert.True(InventoryService.DeliverPending(hero));
            Assert.False(InventoryService.DeliverPending(hero));
            Assert.False(InventoryService.TryEquip(hero, hero.Inventory.IndexOf(shield)));
            Assert.AreEqual(1, hero.Inventory.Count(i => i.Id == shield.Id));
            Assert.True(InventoryService.TryEquip(hero, hero.Inventory.IndexOf(axe)));
            Assert.True(InventoryService.TryEquip(hero, hero.Inventory.IndexOf(shield)));
            Assert.AreSame(shield, hero.Equipment[(int)Slot.OffHand]);
        }

        [Test]
        public void LegacyBowMigratesToDaggerAcrossEquipmentInventoryPendingAndStash()
        {
            var hero = new CharacterState();
            hero.Equipment[(int)Slot.MainHand] = new ItemData { Id = "eq-bow", Slot = Slot.MainHand, Weapon = WeaponType.Bow, Name = "Swift Bow" };
            hero.Equipment[(int)Slot.OffHand] = new ItemData { Id = "eq-shield", Slot = Slot.OffHand, Weapon = WeaponType.HeaterShield, Name = "Heater" };
            hero.Inventory.Add(new ItemData { Id = "bag-bow", Slot = Slot.MainHand, Weapon = WeaponType.Bow, Name = "Hunter Bow" });
            hero.PendingItems.Add(new ItemData { Id = "pend-bow", Slot = Slot.MainHand, Weapon = WeaponType.Bow, Name = "War Bow" });
            InventoryService.ResolveHands(hero);
            Assert.AreEqual(WeaponType.Dagger, hero.Equipment[(int)Slot.MainHand].Weapon);
            Assert.AreEqual("Swift Dagger", hero.Equipment[(int)Slot.MainHand].Name);
            Assert.AreEqual(WeaponType.HeaterShield, hero.Equipment[(int)Slot.OffHand].Weapon);
            Assert.AreEqual(WeaponType.Dagger, hero.Inventory[0].Weapon);
            Assert.AreEqual("Hunter Dagger", hero.Inventory[0].Name);
            Assert.AreEqual(WeaponType.Dagger, hero.PendingItems[0].Weapon);
            Assert.AreEqual("War Dagger", hero.PendingItems[0].Name);
            var stash = new SharedStashData();
            stash.Tabs[1].Items.Add(new ItemData { Id = "stash-bow", Slot = Slot.MainHand, Weapon = WeaponType.Bow, Name = "Astral Bow" });
            InventoryService.NormalizeStash(stash);
            Assert.AreEqual(WeaponType.Dagger, stash.Tabs[1].Items[0].Weapon);
            Assert.AreEqual("Astral Dagger", stash.Tabs[1].Items[0].Name);
        }

        [Test]
        public void SlotSpecificRelicSequenceIsReplayableAndReachesEveryMainHandPower()
        {
            var first = new ItemGenerator(114);
            var replay = new ItemGenerator(114);
            var seen = new HashSet<LegendaryPower>();
            for (int i = 0; i < 256; ++i)
            {
                var item = first.Generate(25, Rarity.Legendary, Slot.MainHand);
                var other = replay.Generate(25, Rarity.Legendary, Slot.MainHand);
                Assert.AreEqual(Slot.MainHand, item.Slot);
                Assert.AreEqual(other.Weapon, item.Weapon);
                CollectionAssert.AreEqual(other.Powers, item.Powers);
                seen.Add(item.Powers.Single());
            }
            CollectionAssert.AreEquivalent(ItemCatalog.Relics.Where(r => r.Slot == Slot.MainHand).Select(r => r.Power), seen);
        }

        [Test]
        public void BingoAndBountiesNeverRequireKillOrWaveGrinds()
        {
            var forbidden = new[] { VaultProgressKind.Kills, VaultProgressKind.Champions,
                VaultProgressKind.Guardians, VaultProgressKind.SpawnersFizzled };
            for (int seed = 0; seed < 256; seed++)
            {
                Assert.False(VaultChallenges.GenerateBingo(seed).Tiles.Any(t => forbidden.Contains(t.Kind)));
                CollectionAssert.DoesNotContain(forbidden, VaultChallenges.RollBounty(seed, seed, new()).Kind);
            }
        }

        [Test]
        public void IndependentBingoCellsSurviveJsonAndReplay()
        {
            var card = VaultChallenges.GenerateBingo(28);
            Assert.AreEqual(9, card.Tiles.Length);
            Assert.AreEqual(9, card.Tiles.Select(t => t.Kind).Distinct().Count());
            Assert.AreEqual(JsonUtility.ToJson(card), JsonUtility.ToJson(VaultChallenges.GenerateBingo(28)));
            Assert.False(VaultChallenges.Advance(card, VaultProgressKind.Extractions));
            Assert.True(VaultChallenges.Advance(card, card.Tiles[4].Kind));
            var restored = JsonUtility.FromJson<BingoCardState>(JsonUtility.ToJson(card));
            Assert.AreEqual(1, restored.Tiles.Sum(t => t.Progress));
            Assert.AreEqual(1, restored.Tiles[4].Progress);
            Assert.AreNotSame(card.Tiles[4], restored.Tiles[4]);
            Assert.False(new BingoTileState { Target = 0 }.Complete);
        }

        static void Fill(BingoCardState card, int index)
        {
            var tile = card.Tiles[index];
            Assert.Positive(tile.Target);
            for (int i = tile.Progress; i < tile.Target; i++)
                Assert.True(VaultChallenges.Advance(card, tile.Kind));
            Assert.True(tile.Complete);
            Assert.False(VaultChallenges.Advance(card, tile.Kind));
            Assert.AreEqual(tile.Target, tile.Progress);
        }

        [TestCase(0, 1, 2)]
        [TestCase(3, 4, 5)]
        [TestCase(6, 7, 8)]
        [TestCase(0, 3, 6)]
        [TestCase(1, 4, 7)]
        [TestCase(2, 5, 8)]
        [TestCase(0, 4, 8)]
        [TestCase(2, 4, 6)]
        public void OnlyCompleteRowsColumnsAndDiagonalsUpgradeCrates(int a, int b, int c)
        {
            var card = VaultChallenges.GenerateBingo(47);
            Fill(card, a);
            Fill(card, b);
            Assert.Zero(card.CompletedLines);
            Assert.AreEqual(CompletionCrateTier.Standard, VaultChallenges.CrateTier(card.CompletedLines));
            Fill(card, c);
            Assert.AreEqual(1, card.CompletedLines);
            Assert.AreEqual(CompletionCrateTier.Gilded, VaultChallenges.CrateTier(card.CompletedLines));
            for (int i = 0; i < 9; ++i) Fill(card, i);
            Assert.AreEqual(8, card.CompletedLines);
            Assert.AreEqual(CompletionCrateTier.Omega, VaultChallenges.CrateTier(2));
            Assert.AreEqual(CompletionCrateTier.Omega, VaultChallenges.CrateTier(card.CompletedLines));
        }

        [Test]
        public void RerollRejectsAllCurrentTasksAndProgressStopsBeingClaimableAfterClaim()
        {
            var slots = new List<BountyData>();
            for (int i = 0; i < 50; ++i)
            {
                var next = VaultChallenges.RollBounty(91, i, slots);
                Assert.AreEqual(JsonUtility.ToJson(next), JsonUtility.ToJson(VaultChallenges.RollBounty(91, i, slots)));
                Assert.False(slots.Any(b => b.Kind == next.Kind));
                Assert.Positive(next.Target);
                Assert.Positive(next.RewardExperience);
                Assert.Positive(next.RewardGold);
                Assert.False(next.Claimable);
                next.Progress = next.Target;
                Assert.True(next.Claimable);
                next.Claimed = true;
                Assert.False(next.Claimable);
                if (slots.Count == 3) slots.RemoveAt(0);
                slots.Add(next);
            }
        }

        [Test]
        public void InvalidVaultStateCannotOverwriteTheLastGoodSave()
        {
            var dir = Path.Combine(Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR") ?? Path.GetTempPath(),
                Guid.NewGuid().ToString("N"));
            var storage = new SaveManager(dir);
            try
            {
                var hero = ProgressionService.Create(Class.Vanguard, "Thorn");
                var save = new SaveData { Character = hero };
                var reserved = new ItemGenerator(25).Generate(7, Rarity.Rare);
                hero.PendingItems.Add(reserved);
                Assert.True(storage.Save(save), storage.LastError);
                hero.Inventory.Add(reserved);
                Assert.False(storage.Save(save));
                hero.Inventory.Remove(reserved);
                hero.PendingItems.Add(hero.Equipment[(int)Slot.MainHand]);
                Assert.False(storage.Save(save));
                hero.PendingItems.RemoveAt(1);
                hero.PendingVaultSummary = new VaultRunSummaryData { CrateEarned = true, TimedOut = true };
                Assert.False(storage.Save(save));
                hero.PendingVaultSummary = null;
                hero.Bounties.Add(new BountyData { Target = 1, Progress = 2 });
                Assert.False(storage.Save(save));
                var restored = storage.Load(0).Character;
                Assert.AreEqual(reserved.Id, restored.PendingItems.Single().Id);
                Assert.IsNull(restored.PendingVaultSummary);
                Assert.IsEmpty(restored.Bounties);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
