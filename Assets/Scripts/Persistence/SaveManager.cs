using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Persistence
{
    // Main-thread service. Each slot and the account stash are independent JSON documents.
    public sealed class SaveManager
    {
        public string DirectoryPath { get; }
        public string LastError { get; private set; }

        public SaveManager(string directory = null)
        {
            directory ??= Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR");
            DirectoryPath = string.IsNullOrWhiteSpace(directory) ? Path.Combine(Application.persistentDataPath, "Saves") : directory;
        }

        string SlotPath(int slot) => Path.Combine(DirectoryPath, $"slot-{slot}.json");
        public bool HasSlotFile(int slot) => (uint)slot < GameLimits.SaveSlots && File.Exists(SlotPath(slot));

        string StashPath => Path.Combine(DirectoryPath, "stash.json");

        public static bool CanPlay(SaveData data) =>
            data?.Character != null && !(data.Character.Hardcore && data.Character.IsDead);

        public SaveData Load(int slot)
        {
            LastError = null;
            if ((uint)slot >= GameLimits.SaveSlots) return null;
            // JsonUtility constructs field initializers even for "{}". Require explicit fields on disk.
            var blank = new SaveData { Version = -1, SlotIndex = -1, Character = null, Options = null };
            return Read(SlotPath(slot), blank, data =>
                data.Version != SaveData.CurrentVersion ? Fail("Incompatible legacy save. Delete slot to reuse.") :
                data.SavedUtcTicks > 0 && Valid(data, slot));
        }

        public bool Save(SaveData data)
        {
            LastError = null;
            if (data == null || !Valid(data, data.SlotIndex)) return Fail("Invalid character save.");
            // Explicit deletion is required before reusing a memorial or a damaged slot.
            var existing = Load(data.SlotIndex);
            if (LastError != null) return false;
            if (existing != null && !CanPlay(existing)) return Fail("This hardcore memorial is read-only.");
            data.SavedUtcTicks = DateTime.UtcNow.Ticks;
            return Write(SlotPath(data.SlotIndex), data);
        }

        public bool Delete(int slot)
        {
            LastError = null;
            if ((uint)slot >= GameLimits.SaveSlots) return Fail("Invalid slot.");
            try
            {
                File.Delete(SlotPath(slot));
                return true;
            }
            catch (Exception ex) when (StorageError(ex)) { return Fail(ex.Message); }
        }

        public SharedStashData LoadStash()
        {
            LastError = null;
            var stash = Read(StashPath, new SharedStashData { Version = 0, Tabs = null },
                data => data.Version != SharedStashData.CurrentVersion || ValidStash(data));
            if (stash == null) return new SharedStashData();
            if (stash.Version == SharedStashData.CurrentVersion) return stash;
            LastError = null;
            return new SharedStashData();
        }

        public bool SaveStash(SharedStashData stash)
        {
            LastError = null;
            if (!ValidStash(stash)) return Fail("Invalid shared stash.");
            LoadStash();
            return LastError == null && Write(StashPath, stash);
        }

        bool Fail(string message)
        {
            LastError = message;
            return false;
        }

        static bool StorageError(Exception ex) => ex is IOException or UnauthorizedAccessException or
            ArgumentException or NotSupportedException or System.Security.SecurityException;

        T Read<T>(string path, T data, Func<T, bool> valid) where T : class
        {
            try
            {
                var json = File.ReadAllText(path);
                JsonUtility.FromJsonOverwrite(json, data);
                if (data != null && valid(data)) return data;
                LastError ??= "Invalid or unsupported save file.";
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (Exception ex) when (StorageError(ex)) { Fail(ex.Message); }
            return null;
        }

        bool Write(string path, object data)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception ex) when (StorageError(ex)) { return Fail(ex.Message); }
            finally
            {
                try { File.Delete(temp); }
                catch (Exception ex) when (StorageError(ex)) { /* A stale temp is never loaded. */ }
            }
        }

        static bool UniqueIds<T>(List<T> values, int size) where T : Enum
        {
            if (values == null || values.Count > size) return false;
            var seen = new HashSet<T>();
            foreach (var value in values)
                if ((uint)Convert.ToInt32(value) >= size || !seen.Add(value)) return false;
            return true;
        }

        static bool Valid(SaveData data, int slot)
        {
            var c = data.Character;
            if ((uint)slot >= GameLimits.SaveSlots || data.SlotIndex != slot || data.Version != SaveData.CurrentVersion ||
                c == null || data.Options == null || c.Level < 1 || c.Level > GameLimits.MaxLevel ||
                c.Experience < 0 || c.ParagonLevel < 0 || c.PassivePoints < 0 ||
                (uint)c.Act > (uint)ActId.AstralRift || (uint)c.LootFilter > (uint)LootFilterLevel.LegendaryPlus ||
                c.Equipment?.Length != GameLimits.EquipmentSlots || c.Currency?.Length != GameLimits.CurrencyTypes ||
                c.FlaskCharges?.Length != GameLimits.Flasks || c.SkillBar?.Length != GameLimits.SkillSlots ||
                c.Inventory == null || c.Inventory.Count > GameLimits.BagSize || c.CompletedQuests == null ||
                c.PassiveNodes == null || c.Waystones == null || c.Gold < 0 || c.ArcaneDust < 0 || c.Scrap < 0 ||
                c.VeiledCrystals < 0 || Array.Exists(c.Currency, n => n < 0) ||
                !UniqueIds(c.Skills, 18) || !UniqueIds(c.Supports, 12) || !UniqueIds(c.Keystones, 6) ||
                !UniqueIds(c.Waypoints, 5) || !UniqueIds(c.DefeatedBosses, 4)) return false;

            // Unity can materialize a blank inline object for null.
            c.PendingItems ??= new List<ItemData>();
            c.Bounties ??= new List<BountyData>();
            if (c.PendingVaultSummary is { CrateEarned: false }) c.PendingVaultSummary = null;
            if (c.PendingVaultSummary is { } s && (!s.Extracted || !s.ObjectiveComplete || s.TimedOut ||
                s.CrateClaimed || (uint)s.Objective > (uint)VaultObjectiveKind.GuardianHunt ||
                (uint)s.CrateTier > (uint)CompletionCrateTier.Omega)) return false;
            if ((uint)c.HunterFilter > (uint)HunterFilter.Spawners || c.Bounties.Count > GameLimits.BountySlots ||
                c.Bounties.Exists(b => b == null || (uint)b.Kind > (uint)VaultProgressKind.OmegaRooms ||
                    b.Target < 1 || b.Progress < 0 || b.Progress > b.Target || b.RewardGold < 0 ||
                    b.RewardExperience < 0)) return false;

            var nodes = new HashSet<int>();
            foreach (int id in c.PassiveNodes)
                if ((uint)id >= GameLimits.PassiveNodes || !nodes.Add(id)) return false;
            foreach (var link in c.SkillBar)
                if (link == null || (link.HasSkill && (uint)link.Skill > (uint)SkillId.WhirlingBlades) ||
                    !UniqueIds(link.Supports, 12) || link.Supports.Count > GameLimits.SupportsPerSkill) return false;
            foreach (var stone in c.Waystones)
                if (stone == null || stone.Tier < 1 || stone.Tier > GameLimits.MaxTier || !UniqueIds(stone.Modifiers, 6)) return false;

            var ids = new HashSet<string>();
            foreach (var item in c.Equipment)
                if (!ItemData.IsEmpty(item) && !ValidItem(item, ids)) return false;
            return c.Inventory.Count <= c.BagCapacity() && c.Inventory.TrueForAll(item => ValidItem(item, ids)) &&
                c.PendingItems.TrueForAll(item => ValidItem(item, ids));
        }

        static bool ValidStash(SharedStashData stash)
        {
            if (stash?.Version != SharedStashData.CurrentVersion || stash.Tabs?.Length != GameLimits.StashTabs) return false;
            var ids = new HashSet<string>();
            foreach (var tab in stash.Tabs)
                if (tab?.Items == null || tab.Items.Count > GameLimits.BagSize ||
                    !tab.Items.TrueForAll(item => ValidItem(item, ids))) return false;
            return true;
        }

        static bool ValidItem(ItemData item, HashSet<string> ids) =>
            !ItemData.IsEmpty(item) && ids.Add(item.Id) && (uint)item.Slot < GameLimits.EquipmentSlots &&
            (uint)item.Rarity <= (uint)Rarity.Mythic && (uint)item.Weapon <= (uint)WeaponType.TowerShield &&
            item.Level >= 1 && item.Level <= GameLimits.MaxLevel + GameLimits.MaxTier &&
            UniqueIds(item.Powers, 24) && item.Powers.Count <= 2 && item.Affixes != null &&
            item.Affixes.Count <= 6 && item.Affixes.TrueForAll(a => a != null && (uint)a.Stat <= (uint)StatId.PlunderBonusPercent);
    }
}
