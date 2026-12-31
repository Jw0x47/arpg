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
                hero.Inventory.Exists(i => i.Id == item.Id) ||
                Array.Exists(hero.Equipment, i => !ItemData.IsEmpty(i) && i.Id == item.Id)) return false;
            hero.Inventory.Add(item);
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
            var previous = hero.Equipment[(int)slot];
            hero.Equipment[(int)slot] = item;
            if (ItemData.IsEmpty(previous)) hero.Inventory.RemoveAt(index);
            else hero.Inventory[index] = previous;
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
            if ((uint)index >= hero.Inventory.Count) return false;
            int value = Price(hero.Inventory[index]) / 4;
            if (hero.Gold > int.MaxValue - value) return false;
            hero.Gold += value;
            hero.Inventory.RemoveAt(index);
            return true;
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
