using System;
using System.Collections.Generic;
using Ashenfall.Core;

namespace Ashenfall.Items
{
    public static class InventoryService
    {
        public static int Capacity(CharacterState hero) => hero.BagCapacity();

        public static bool TryAdd(CharacterState hero, ItemData item)
        {
            if (ItemData.IsEmpty(item) || hero.Inventory.Count >= Capacity(hero) ||
                hero.Inventory.Exists(i => i.Id == item.Id) || hero.PendingItems.Exists(i => i.Id == item.Id) ||
                Array.Exists(hero.Equipment, i => !ItemData.IsEmpty(i) && i.Id == item.Id)) return false;
            hero.Inventory.Add(item);
            return true;
        }

        // Returns previously removed items to the bag, all or nothing.
        public static bool CanRestore(CharacterState hero, IReadOnlyList<ItemData> items)
        {
            if (hero == null || items == null || items.Count == 0 || hero.Inventory.Count + items.Count > Capacity(hero))
                return false;
            var seen = new HashSet<string>();
            foreach (var item in items)
            {
                if (ItemData.IsEmpty(item) || !seen.Add(item.Id) || hero.Inventory.Exists(i => i.Id == item.Id) ||
                    hero.PendingItems.Exists(i => i.Id == item.Id) ||
                    Array.Exists(hero.Equipment, i => !ItemData.IsEmpty(i) && i.Id == item.Id)) return false;
            }
            return true;
        }

        public static bool TryRestore(CharacterState hero, IReadOnlyList<ItemData> items)
        {
            if (!CanRestore(hero, items)) return false;
            foreach (var item in items) hero.Inventory.Add(item);
            return true;
        }

        static bool BothHands(CharacterState hero)
        {
            var main = hero.Equipment[(int)Slot.MainHand];
            return !ItemData.IsEmpty(main) && main.Weapon.IsTwoHanded();
        }

        // Reserve displaced shields when the bag is full.
        public static void ResolveHands(CharacterState hero)
        {
            var off = hero.Equipment[(int)Slot.OffHand];
            if (!BothHands(hero) || ItemData.IsEmpty(off)) return;
            hero.Equipment[(int)Slot.OffHand] = null;
            if (hero.Inventory.Count < Capacity(hero)) hero.Inventory.Add(off);
            else hero.PendingItems.Add(off);
        }

        public static bool DeliverPending(CharacterState hero)
        {
            int count = Math.Min(Capacity(hero) - hero.Inventory.Count, hero.PendingItems.Count);
            if (count <= 0) return false;
            hero.Inventory.AddRange(hero.PendingItems.GetRange(0, count));
            hero.PendingItems.RemoveRange(0, count);
            return true;
        }

        public static bool TryEquip(CharacterState hero, int index, IGameEventBus bus = null, Slot? target = null)
        {
            if ((uint)index >= hero.Inventory.Count) return false;
            var item = hero.Inventory[index];
            if (ItemData.IsEmpty(item)) return false;
            var slot = target ?? item.Slot;
            if ((uint)slot >= GameLimits.EquipmentSlots || slot != item.Slot) return false;
            if (slot == Slot.OffHand && (BothHands(hero) || item.Weapon.IsTwoHanded())) return false;
            var previous = hero.Equipment[(int)slot];
            if (slot == Slot.Bag)
            {
                int afterCount = ItemData.IsEmpty(previous) ? hero.Inventory.Count - 1 : hero.Inventory.Count;
                if (Math.Max(afterCount, hero.JunkCount) > CharacterState.BagCapacity(item)) return false;
            }
            hero.Equipment[(int)slot] = item;
            if (ItemData.IsEmpty(previous)) hero.Inventory.RemoveAt(index);
            else hero.Inventory[index] = previous;
            if (slot == Slot.MainHand) ResolveHands(hero);
            bus?.Publish(new EquipmentChangedEvent { Character = hero, Slot = slot });
            return true;
        }

        public static bool TryUnequip(CharacterState hero, Slot slot, IGameEventBus bus = null)
        {
            if ((uint)slot >= GameLimits.EquipmentSlots) return false;
            int capacity = slot == Slot.Bag ? GameLimits.BaseBagSize : Capacity(hero);
            if (hero.Inventory.Count >= capacity || hero.JunkCount > capacity) return false;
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
