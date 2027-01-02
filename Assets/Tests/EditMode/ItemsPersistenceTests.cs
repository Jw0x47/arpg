using System;
using System.IO;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Progression;
using NUnit.Framework;

namespace Ashenfall.Tests.EditMode
{
    public class ItemsPersistenceTests
    {
        SaveManager saves;
        SaveData data;
        ItemGenerator loot;

        [SetUp]
        public void CreateProfile()
        {
            var root = Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR") ?? Path.GetTempPath();
            saves = new SaveManager(Path.Combine(root, Guid.NewGuid().ToString("N")));
            data = new SaveData { Character = ProgressionService.Create("Ásta"), Seed = 17 };
            loot = new ItemGenerator(17);
        }

        [TearDown]
        public void CleanProfile()
        {
            if (Directory.Exists(saves.DirectoryPath)) Directory.Delete(saves.DirectoryPath, true);
        }

        [Test]
        public void OverrideHonored()
        {
            var root = Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR");
            if (!string.IsNullOrEmpty(root)) Assert.AreEqual(root, new SaveManager().DirectoryPath);
        }

        [Test]
        public void RepeatedAtomicWritesAcrossSlots()
        {
            data.Character.Inventory.Add(loot.Generate(50, Rarity.Mythic));
            data.Character.Waystones.Add(loot.Waystone(15));
            data.Character.PassivePoints = 1;
            PassiveTree.TryAllocate(data.Character, 5);
            for (int i = 0; i < 3; i++)
            {
                data.SlotIndex = i;
                Assert.True(saves.Save(data), saves.LastError);
                data.Character.Gold = i + 200;
                Assert.True(saves.Save(data), saves.LastError);
            }
            Assert.AreEqual(3, Directory.GetFiles(saves.DirectoryPath).Length);
            for (int i = 0; i < 3; i++)
            {
                var loaded = saves.Load(i);
                Assert.NotNull(loaded, saves.LastError);
                Assert.AreEqual(17, loaded.Seed);
                Assert.AreEqual(i + 200, loaded.Character.Gold);
                Assert.AreEqual("Ásta", loaded.Character.Name);
                Assert.AreEqual(data.Character.Inventory[0].Id, loaded.Character.Inventory[0].Id);
                CollectionAssert.AreEqual(data.Character.Inventory[0].Powers, loaded.Character.Inventory[0].Powers);
                Assert.AreEqual(15, loaded.Character.Waystones[0].Tier);
                Assert.AreEqual(5, loaded.Character.PassiveNodes[0]);
                Assert.AreEqual(WeaponType.HeaterShield, loaded.Character.Equipment[1].Weapon);
                Assert.True(ItemData.IsEmpty(loaded.Character.Equipment[2]));
            }
            Assert.IsNull(saves.Load(-1));
            Assert.False(saves.Delete(3));
            Assert.True(saves.Delete(1));
            Assert.IsNull(saves.Load(1));
            Assert.NotNull(saves.Load(0));
        }

        [Test]
        public void HardcoreDeathBlocksStaleSave()
        {
            data.Character.Hardcore = true;
            Assert.True(saves.Save(data));
            var stale = saves.Load(0);
            data.Character.IsDead = true;
            Assert.True(saves.Save(data));
            Assert.False(saves.Save(stale));
            Assert.False(SaveManager.CanPlay(saves.Load(0)));
            Assert.True(saves.Delete(0));
            Assert.True(saves.Save(stale));
        }

        [Test]
        public void SharedTabTransfersPersistAfterCharacterDeletion()
        {
            var stash = saves.LoadStash();
            for (int i = 0; i < 3; i++)
            {
                data.Character.Inventory.Add(loot.Generate(i + 1, Rarity.Rare));
                Assert.True(InventoryService.Deposit(data.Character, stash, i, 0));
            }
            Assert.True(saves.Save(data));
            Assert.True(saves.SaveStash(stash));
            Assert.True(saves.Delete(0));
            var loaded = saves.LoadStash();
            var other = CharacterState.Create("Enna");
            for (int i = 0; i < 3; i++)
            {
                Assert.True(InventoryService.Withdraw(other, loaded, i, 0));
                Assert.AreEqual(i + 1, other.Inventory[i].Level);
                Assert.False(InventoryService.Withdraw(other, loaded, i, 0));
            }
            Assert.True(saves.SaveStash(loaded));
            Assert.IsEmpty(saves.LoadStash().Tabs[1].Items);
        }

        [Test]
        public void LegacyStashResetsAndAcceptsTransfers()
        {
            var legacy = new SharedStashData { Version = 1 };
            legacy.Tabs[0].Items.Add(loot.Generate(1, Rarity.Common));
            Directory.CreateDirectory(saves.DirectoryPath);
            File.WriteAllText(Path.Combine(saves.DirectoryPath, "stash.json"), UnityEngine.JsonUtility.ToJson(legacy));

            var stash = saves.LoadStash();
            Assert.AreEqual(2, stash.Version);
            Assert.Null(saves.LastError);
            foreach (var tab in stash.Tabs) Assert.IsEmpty(tab.Items);
            var item = loot.Generate(1, Rarity.Magic, Slot.Magnet);
            data.Character.Inventory.Add(item);
            Assert.True(InventoryService.Deposit(data.Character, stash, 0, 0));
            Assert.True(saves.SaveStash(stash), saves.LastError);
            Assert.AreEqual(item.Id, saves.LoadStash().Tabs[0].Items[0].Id);
        }

        [Test]
        public void SaveValidatesEquippedBagCapacity()
        {
            var hero = data.Character;
            for (int i = 0; i <= GameLimits.BaseBagSize; i++)
                hero.Inventory.Add(loot.Generate(1, Rarity.Common));
            Assert.False(saves.Save(data));
            hero.Equipment[(int)Slot.Bag] = loot.Generate(1, Rarity.Common, Slot.Bag);
            Assert.True(saves.Save(data), saves.LastError);
            Assert.AreEqual(21, saves.Load(0).Character.Inventory.Count);
        }

        [Test]
        public void CorruptStashRemainsRecoverable()
        {
            Assert.True(saves.SaveStash(new SharedStashData()));
            string path = Directory.GetFiles(saves.DirectoryPath)[0];
            File.WriteAllText(path, "{\"Version\":2}");
            var fallback = saves.LoadStash();
            Assert.AreEqual(3, fallback.Tabs.Length);
            Assert.NotNull(saves.LastError);
            Assert.False(saves.SaveStash(fallback));
            Assert.AreEqual("{\"Version\":2}", File.ReadAllText(path));
        }

        [TestCase("{oops")]
        [TestCase("{}")]
        [TestCase("{\"Version\":99}")]
        public void MalformedSlotIsNotOverwritten(string json)
        {
            Assert.True(saves.Save(data));
            string path = Directory.GetFiles(saves.DirectoryPath)[0];
            File.WriteAllText(path, json);
            Assert.IsNull(saves.Load(0));
            Assert.NotNull(saves.LastError);
            Assert.False(saves.Save(data));
            Assert.AreEqual(json, File.ReadAllText(path));
        }

        [Test]
        public void InvalidStateCannotReplaceGoodSave()
        {
            Assert.True(saves.Save(data));
            data.Character.Currency = new int[0];
            Assert.False(saves.Save(data));
            Assert.AreEqual(7, saves.Load(0).Character.Currency.Length);
        }

        [Test]
        public void ToggleLockBlocksSellAndSalvage()
        {
            var hero = data.Character;
            var item = loot.Generate(10, Rarity.Rare);
            hero.Inventory.Add(item);

            Assert.False(InventoryService.ToggleLock(hero, -1));
            Assert.False(InventoryService.ToggleLock(hero, 1));
            Assert.True(InventoryService.ToggleLock(hero, 0));
            Assert.True(item.Locked);

            int startGold = hero.Gold;
            Assert.False(InventoryService.Sell(hero, 0));
            Assert.False(loot.Salvage(hero, 0));
            Assert.AreEqual(1, hero.Inventory.Count);
            Assert.AreEqual(startGold, hero.Gold);

            Assert.True(InventoryService.ToggleLock(hero, 0));
            Assert.False(item.Locked);
            Assert.True(InventoryService.Sell(hero, 0));
            Assert.AreEqual(0, hero.Inventory.Count);
            Assert.AreEqual(startGold + InventoryService.Price(item) / 4, hero.Gold);
        }

        [Test]
        public void PreviewAndSellBulkRespectLockRarityAndDeliverPending()
        {
            var hero = data.Character;
            var common = loot.Generate(4, Rarity.Common);
            var magic = loot.Generate(8, Rarity.Magic);
            var lockedMagic = loot.Generate(8, Rarity.Magic);
            lockedMagic.Locked = true;
            var rare = loot.Generate(12, Rarity.Rare);
            var mythic = loot.Generate(20, Rarity.Mythic);
            var pending = loot.Generate(15, Rarity.Legendary);

            hero.Inventory.AddRange(new[] { common, magic, lockedMagic, rare, mythic });
            hero.PendingItems.Add(pending);

            int expectedMagicGold = InventoryService.Price(common) / 4 + InventoryService.Price(magic) / 4;
            int expectedRareGold = expectedMagicGold + InventoryService.Price(rare) / 4;
            int expectedAllGold = expectedRareGold + InventoryService.Price(mythic) / 4;

            Assert.AreEqual((2, expectedMagicGold), InventoryService.PreviewSellBulk(hero, Rarity.Magic));
            Assert.AreEqual((3, expectedRareGold), InventoryService.PreviewSellBulk(hero, Rarity.Rare));
            Assert.AreEqual((4, expectedAllGold), InventoryService.PreviewSellBulk(hero, Rarity.Mythic));

            int startGold = hero.Gold;
            var soldMagic = InventoryService.SellBulk(hero, Rarity.Magic);
            Assert.AreEqual((2, expectedMagicGold), soldMagic);
            Assert.AreEqual(startGold + expectedMagicGold, hero.Gold);
            Assert.AreEqual(0, hero.PendingItems.Count);
            CollectionAssert.AreEqual(new[] { lockedMagic.Id, rare.Id, mythic.Id, pending.Id },
                hero.Inventory.ConvertAll(i => i.Id));

            int rareGain = InventoryService.Price(rare) / 4;
            Assert.AreEqual((1, rareGain), InventoryService.SellBulk(hero, Rarity.Rare));
            Assert.AreEqual(startGold + expectedMagicGold + rareGain, hero.Gold);

            int allGain = InventoryService.Price(mythic) / 4 + InventoryService.Price(pending) / 4;
            Assert.AreEqual((2, allGain), InventoryService.SellBulk(hero, Rarity.Mythic));
            Assert.AreEqual(startGold + expectedMagicGold + rareGain + allGain, hero.Gold);
            Assert.AreEqual(1, hero.Inventory.Count);
            Assert.AreEqual(lockedMagic.Id, hero.Inventory[0].Id);
            Assert.AreEqual((0, 0), InventoryService.SellBulk(hero, Rarity.Mythic));
        }

        [Test]
        public void CountAndSalvageBulkRespectLockRarityAndDeliverPending()
        {
            var hero = data.Character;
            var common = loot.Generate(5, Rarity.Common);
            var magic = loot.Generate(10, Rarity.Magic);
            var lockedRare = loot.Generate(15, Rarity.Rare);
            lockedRare.Locked = true;
            var rare = loot.Generate(15, Rarity.Rare);
            var legendary = loot.Generate(25, Rarity.Legendary);
            var pending = loot.Generate(30, Rarity.Mythic);

            hero.Inventory.AddRange(new[] { common, magic, lockedRare, rare, legendary });
            hero.PendingItems.Add(pending);

            Assert.AreEqual(2, ItemGenerator.CountSalvageBulk(hero, Rarity.Magic));
            Assert.AreEqual(3, ItemGenerator.CountSalvageBulk(hero, Rarity.Rare));
            Assert.AreEqual(4, ItemGenerator.CountSalvageBulk(hero, Rarity.Mythic));

            // Compare bulk orb/material totals against sequential single-item salvages with same seed.
            var bulkGen = new ItemGenerator(99);
            var singleGen = new ItemGenerator(99);
            var refSingleHero = ProgressionService.Create("Ref");
            refSingleHero.Inventory.AddRange(new[] { common, magic });
            Assert.True(singleGen.Salvage(refSingleHero, 0));
            Assert.True(singleGen.Salvage(refSingleHero, 0));

            var resMagic = bulkGen.SalvageBulk(hero, Rarity.Magic);
            Assert.AreEqual((2, refSingleHero.Scrap, refSingleHero.ArcaneDust, refSingleHero.VeiledCrystals), resMagic);
            CollectionAssert.AreEqual(refSingleHero.Currency, hero.Currency);
            Assert.AreEqual(0, hero.PendingItems.Count);
            CollectionAssert.AreEqual(new[] { lockedRare.Id, rare.Id, legendary.Id, pending.Id },
                hero.Inventory.ConvertAll(i => i.Id));

            var resRare = bulkGen.SalvageBulk(hero, Rarity.Rare);
            Assert.AreEqual((1, 1 + 15 / 5 + (int)Rarity.Rare, (int)Rarity.Rare, (int)Rarity.Rare - 1), resRare);

            var resAll = bulkGen.SalvageBulk(hero, Rarity.Mythic);
            int expectedAllScrap = (1 + 25 / 5 + (int)Rarity.Legendary) + (1 + 30 / 5 + (int)Rarity.Mythic);
            int expectedAllDust = (int)Rarity.Legendary + (int)Rarity.Mythic;
            int expectedAllCrystals = ((int)Rarity.Legendary - 1) + ((int)Rarity.Mythic - 1);
            Assert.AreEqual((2, expectedAllScrap, expectedAllDust, expectedAllCrystals), resAll);
            Assert.AreEqual(1, hero.Inventory.Count);
            Assert.AreEqual(lockedRare.Id, hero.Inventory[0].Id);
            Assert.AreEqual((0, 0, 0, 0), bulkGen.SalvageBulk(hero, Rarity.Mythic));
        }

        [Test]
        public void SellBulkRejectsGoldOverflow()
        {
            var hero = data.Character;
            var item = loot.Generate(10, Rarity.Rare);
            hero.Inventory.Add(item);
            int price = InventoryService.Price(item) / 4;
            hero.Gold = int.MaxValue - price + 1;

            Assert.AreEqual((0, 0), InventoryService.SellBulk(hero, Rarity.Mythic));
            Assert.AreEqual(1, hero.Inventory.Count);
            Assert.AreEqual(int.MaxValue - price + 1, hero.Gold);
        }

        [Test]
        public void ItemLockedStateRoundTripsThroughSaveManager()
        {
            var lockedItem = loot.Generate(20, Rarity.Legendary);
            lockedItem.Locked = true;
            var unlockedItem = loot.Generate(20, Rarity.Rare);
            data.Character.Inventory.Add(lockedItem);
            data.Character.Inventory.Add(unlockedItem);

            Assert.True(saves.Save(data), saves.LastError);
            var loaded = saves.Load(0);
            Assert.NotNull(loaded, saves.LastError);
            Assert.AreEqual(2, loaded.Character.Inventory.Count);
            Assert.True(loaded.Character.Inventory[0].Locked);
            Assert.False(loaded.Character.Inventory[1].Locked);
        }
    }
}
