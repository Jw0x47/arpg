using System;
using System.Collections.Generic;
using Ashenfall.Core;

namespace Ashenfall.Items
{
    public static class InventoryService
    {
        public static bool TryAdd(CharacterState hero, ItemData item)
        {
            if (ItemData.IsEmpty(item) || hero.Inventory.Count >= GameLimits.BagSize ||
                hero.Inventory.Exists(i => i.Id == item.Id) || hero.PendingItems.Exists(i => i.Id == item.Id) ||
                Array.Exists(hero.Equipment, i => !ItemData.IsEmpty(i) && i.Id == item.Id)) return false;
            hero.Inventory.Add(item);
            return true;
        }

        static bool BothHands(CharacterState hero)
        {
            var main = hero.Equipment[(int)Slot.MainHand];
            return !ItemData.IsEmpty(main) && main.Weapon.IsTwoHanded();
        }

        public static void NormalizeItem(ItemData item)
        {
            if (ItemData.IsEmpty(item) || item.Weapon != WeaponType.Bow) return;
            item.Weapon = WeaponType.Dagger;
            if (!string.IsNullOrEmpty(item.Name) && item.Name.Contains("Bow"))
                item.Name = item.Name.Replace("Bow", "Dagger");
        }

        static void NormalizeCharacterWeapons(CharacterState hero)
        {
            if (hero == null) return;
            if (hero.Equipment != null)
                for (int i = 0; i < hero.Equipment.Length; i++)
                    NormalizeItem(hero.Equipment[i]);
            if (hero.Inventory != null)
                for (int i = 0; i < hero.Inventory.Count; i++)
                    NormalizeItem(hero.Inventory[i]);
            if (hero.PendingItems != null)
                for (int i = 0; i < hero.PendingItems.Count; i++)
                    NormalizeItem(hero.PendingItems[i]);
        }

        public static void NormalizeStash(SharedStashData stash)
        {
            if (stash?.Tabs == null) return;
            for (int t = 0; t < stash.Tabs.Length; t++)
            {
                var items = stash.Tabs[t]?.Items;
                if (items == null) continue;
                for (int i = 0; i < items.Count; i++)
                    NormalizeItem(items[i]);
            }
        }

        // Also normalize old saves before the first stat calculation. Reserve gear in
        // the character document when both the occupied main slot and bag are full.
        public static void ResolveHands(CharacterState hero)
        {
            NormalizeCharacterWeapons(hero);
            var off = hero.Equipment[(int)Slot.OffHand];
            if (!BothHands(hero) || ItemData.IsEmpty(off)) return;
            hero.Equipment[(int)Slot.OffHand] = null;
            if (hero.Inventory.Count < GameLimits.BagSize) hero.Inventory.Add(off);
            else hero.PendingItems.Add(off);
        }

        public static bool DeliverPending(CharacterState hero)
        {
            int count = Math.Min(GameLimits.BagSize - hero.Inventory.Count, hero.PendingItems.Count);
            if (count <= 0) return false;
            hero.Inventory.AddRange(hero.PendingItems.GetRange(0, count));
            hero.PendingItems.RemoveRange(0, count);
            return true;
        }

        static bool Ring(Slot slot) => slot is Slot.RingLeft or Slot.RingRight;

        public static bool TryEquip(CharacterState hero, int index, IGameEventBus bus = null, Slot? target = null)
        {
            if ((uint)index >= hero.Inventory.Count) return false;
            var item = hero.Inventory[index];
            if (ItemData.IsEmpty(item)) return false;
            var slot = target ?? item.Slot;
            if (Ring(item.Slot) && !target.HasValue && !ItemData.IsEmpty(hero.Equipment[(int)slot]))
            {
                var other = slot == Slot.RingLeft ? Slot.RingRight : Slot.RingLeft;
                if (ItemData.IsEmpty(hero.Equipment[(int)other])) slot = other;
            }
            if ((uint)slot >= GameLimits.EquipmentSlots || (slot != item.Slot && !(Ring(slot) && Ring(item.Slot)))) return false;
            if (slot == Slot.OffHand && (BothHands(hero) || item.Weapon.IsTwoHanded())) return false;
            var previous = hero.Equipment[(int)slot];
            hero.Equipment[(int)slot] = item;
            if (ItemData.IsEmpty(previous)) hero.Inventory.RemoveAt(index);
            else hero.Inventory[index] = previous;
            if (slot == Slot.MainHand) ResolveHands(hero);
            bus?.Publish(new EquipmentChangedEvent { Character = hero, Slot = slot });
            return true;
        }

        public static bool TryUnequip(CharacterState hero, Slot slot, IGameEventBus bus = null)
        {
            if ((uint)slot >= GameLimits.EquipmentSlots || hero.Inventory.Count >= GameLimits.BagSize) return false;
            var item = hero.Equipment[(int)slot];
            if (ItemData.IsEmpty(item)) return false;
            hero.Inventory.Add(item);
            hero.Equipment[(int)slot] = null;
            bus?.Publish(new EquipmentChangedEvent { Character = hero, Slot = slot });
            return true;
        }

        public static bool Deposit(CharacterState hero, SharedStashData stash, int tab, int bagIndex)
        {
            if ((uint)tab >= stash.Tabs.Length || (uint)bagIndex >= hero.Inventory.Count) return false;
            var item = hero.Inventory[bagIndex];
            if (ItemData.IsEmpty(item) || stash.Tabs[tab].Items.Count >= GameLimits.BagSize ||
                Array.Exists(stash.Tabs, t => t.Items.Exists(i => i.Id == item.Id))) return false;
            stash.Tabs[tab].Items.Add(item);
            hero.Inventory.RemoveAt(bagIndex);
            return true;
        }

        public static bool Withdraw(CharacterState hero, SharedStashData stash, int tab, int index)
        {
            if ((uint)tab >= stash.Tabs.Length) return false;
            var items = stash.Tabs[tab].Items;
            if ((uint)index >= items.Count || !TryAdd(hero, items[index])) return false;
            items.RemoveAt(index);
            return true;
        }

        public static int Price(ItemData item) => (item.Level + 5) * (2 + (int)item.Rarity) * 2;

        public static bool Buy(CharacterState hero, List<ItemData> stock, int index)
        {
            if ((uint)index >= stock.Count || ItemData.IsEmpty(stock[index])) return false;
            int price = Price(stock[index]);
            if (hero.Gold < price || !TryAdd(hero, stock[index])) return false;
            hero.Gold -= price;
            stock.RemoveAt(index);
            return true;
        }

        public static bool Sell(CharacterState hero, int index)
        {
            if (hero == null || (uint)index >= hero.Inventory.Count) return false;
            var item = hero.Inventory[index];
            if (ItemData.IsEmpty(item) || item.Locked) return false;
            int value = Price(item) / 4;
            if (hero.Gold > int.MaxValue - value) return false;
            hero.Gold += value;
            hero.Inventory.RemoveAt(index);
            return true;
        }

        public static bool ToggleLock(CharacterState hero, int index)
        {
            if (hero == null || (uint)index >= hero.Inventory.Count || ItemData.IsEmpty(hero.Inventory[index])) return false;
            hero.Inventory[index].Locked = !hero.Inventory[index].Locked;
            return true;
        }

        static bool MatchesBulk(ItemData item, Rarity maxRarity) =>
            !ItemData.IsEmpty(item) && !item.Locked && item.Rarity <= maxRarity;

        public static (int count, int gold) PreviewSellBulk(CharacterState hero, Rarity maxRarity)
        {
            if (hero == null) return (0, 0);
            int count = 0;
            long totalGold = 0;
            foreach (var item in hero.Inventory)
            {
                if (!MatchesBulk(item, maxRarity)) continue;
                count++;
                totalGold += Math.Max(0, Price(item) / 4);
            }
            return (count, (int)Math.Min(int.MaxValue, totalGold));
        }

        public static (int count, int gold) SellBulk(CharacterState hero, Rarity maxRarity)
        {
            if (hero == null) return (0, 0);
            int count = 0;
            long sum = 0;
            foreach (var item in hero.Inventory)
            {
                if (!MatchesBulk(item, maxRarity)) continue;
                count++;
                sum += Math.Max(0, Price(item) / 4);
            }
            if (count == 0 || sum > int.MaxValue) return (0, 0);
            int totalGold = (int)sum;
            if (hero.Gold > int.MaxValue - totalGold) return (0, 0);
            hero.Gold += totalGold;
            hero.Inventory.RemoveAll(item => MatchesBulk(item, maxRarity));
            DeliverPending(hero);
            return (count, totalGold);
        }

        public const int GemPrice = 20;
        public static bool BuyGem(CharacterState hero, SkillId skill) => BuyGem(hero, hero.Skills, skill);
        public static bool BuyGem(CharacterState hero, SupportGemId support) => BuyGem(hero, hero.Supports, support);

        static bool BuyGem<T>(CharacterState hero, List<T> owned, T gem) where T : Enum
        {
            if (!Enum.IsDefined(typeof(T), gem) || hero.Gold < GemPrice || owned.Contains(gem)) return false;
            owned.Add(gem);
            hero.Gold -= GemPrice;
            return true;
        }
    }
}
