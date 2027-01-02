using System;
using System.IO;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Progression;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public sealed class HarvestTransferTests
    {
        SaveManager saves;
        SaveData slot;
        SharedStashData stash;
        ItemData item;
        string Pending => Path.Combine(saves.DirectoryPath, "pending-transfer.json");

        [SetUp]
        public void SetUp()
        {
            var dir = Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR") ?? Path.GetTempPath();
            saves = new SaveManager(Path.Combine(dir, Guid.NewGuid().ToString("N")));
            slot = new SaveData { Character = ProgressionService.Create("Hearth") };
            item = new ItemGenerator(80).Generate(1, Rarity.Rare);
            slot.Character.Inventory.Add(item);
            Assert.True(saves.Save(slot), saves.LastError);
            stash = saves.LoadStash();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(saves.DirectoryPath)) Directory.Delete(saves.DirectoryPath, true);
        }

        [Test]
        public void DepositThenWithdrawOnAnotherSlotMovesOneCopy()
        {
            var prior = JsonUtility.ToJson(stash);
            Assert.True(InventoryService.Deposit(slot.Character, stash, 1, 0));
            Assert.True(saves.SaveTransfer(slot, stash, prior), saves.LastError);
            Assert.IsNull(saves.LastError);
            Assert.False(File.Exists(Pending));
            Assert.IsEmpty(saves.Load(0).Character.Inventory);
            var other = new SaveData { Character = ProgressionService.Create("Fern"), SlotIndex = 1 };
            Assert.True(saves.Save(other));
            var shared = saves.LoadStash();
            prior = JsonUtility.ToJson(shared);
            Assert.True(InventoryService.Withdraw(other.Character, shared, 1, 0));
            Assert.True(saves.SaveTransfer(other, shared, prior), saves.LastError);
            Assert.IsEmpty(saves.LoadStash().Tabs[1].Items);
            Assert.AreEqual(item.Id, saves.Load(1).Character.Inventory[0].Id);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InterruptedTransferRecoversBothFilesBeforeServingEither(bool slotWritten)
        {
            Assert.True(InventoryService.Deposit(slot.Character, stash, 1, 0));
            if (slotWritten) Assert.True(saves.Save(slot));
            else Assert.True(saves.SaveStash(stash));
            File.WriteAllText(Pending, "{\"Slot\":" + JsonUtility.ToJson(slot) + ",\"Stash\":" + JsonUtility.ToJson(stash) + "}");
            var next = new SaveManager(saves.DirectoryPath);
            if (slotWritten) Assert.AreEqual(item.Id, next.LoadStash().Tabs[1].Items[0].Id);
            else Assert.IsEmpty(next.Load(0).Character.Inventory);
            Assert.IsEmpty(next.Load(0).Character.Inventory);
            Assert.AreEqual(item.Id, next.LoadStash().Tabs[1].Items[0].Id);
            Assert.False(File.Exists(Pending));
        }

        [Test]
        public void StaleOrAmbiguousTransferNeverOverwritesEitherDocument()
        {
            var prior = JsonUtility.ToJson(stash);
            stash.Tabs[1].Items.Add(item);
            Assert.False(saves.SaveTransfer(slot, stash, prior));
            stash.Tabs[1].Items.Clear();
            var external = saves.LoadStash();
            external.Tabs[0].Items.Add(new ItemGenerator(63).Generate(2, Rarity.Rare));
            Assert.True(saves.SaveStash(external));
            Assert.True(InventoryService.Deposit(slot.Character, stash, 1, 0));
            Assert.False(saves.SaveTransfer(slot, stash, prior));
            Assert.AreEqual(item.Id, saves.Load(0).Character.Inventory[0].Id);
            Assert.AreEqual(1, saves.LoadStash().Tabs[0].Items.Count);
            Assert.False(File.Exists(Pending));
        }

        [Test]
        public void AnotherSessionCannotResurrectAnItemAfterDeposit()
        {
            var other = new SaveManager(saves.DirectoryPath);
            var old = other.Load(0);
            var prior = JsonUtility.ToJson(stash);
            Assert.True(InventoryService.Deposit(slot.Character, stash, 1, 0));
            Assert.True(saves.SaveTransfer(slot, stash, prior), saves.LastError);
            Assert.False(other.Save(old));
            Assert.False(other.Save(old));
            Assert.IsEmpty(other.Load(0).Character.Inventory);
            Assert.AreEqual(item.Id, other.LoadStash().Tabs[1].Items[0].Id);
        }

        [Test]
        public void SavingACopiedCheckpointAllowsTheOriginalToBank()
        {
            var departure = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(slot));
            Assert.True(saves.Save(departure), saves.LastError);
            Assert.True(saves.Save(departure), saves.LastError);
            slot.Character.Gold += 100;
            Assert.True(saves.Save(slot), saves.LastError);
            Assert.AreEqual(slot.Character.Gold, saves.Load(0).Character.Gold);
        }

        [Test]
        public void CorruptedIntentBlocksWritesUntilRecovered()
        {
            File.WriteAllText(Pending, "{}");
            Assert.IsNull(saves.Load(0));
            Assert.IsNotNull(saves.LastError);
            Assert.False(saves.SaveStash(stash));
            Assert.False(saves.Save(slot));
            Assert.False(saves.Delete(0));
            Assert.True(File.Exists(Pending));
        }
    }
}
