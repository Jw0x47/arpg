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
            data = new SaveData { Character = ProgressionService.Create(Class.Spellweaver, "Ásta"), Seed = 17 };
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
                Assert.True(ItemData.IsEmpty(loaded.Character.Equipment[1]));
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
            var other = CharacterState.Create(Class.Shadowblade, "Enna");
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
        public void CorruptStashRemainsRecoverable()
        {
            Assert.True(saves.SaveStash(new SharedStashData()));
            string path = Directory.GetFiles(saves.DirectoryPath)[0];
            File.WriteAllText(path, "{}");
            var fallback = saves.LoadStash();
            Assert.AreEqual(3, fallback.Tabs.Length);
            Assert.NotNull(saves.LastError);
            Assert.False(saves.SaveStash(fallback));
            Assert.AreEqual("{}", File.ReadAllText(path));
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
    }
}
