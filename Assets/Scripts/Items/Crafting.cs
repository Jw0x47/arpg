using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Items
{
    public sealed partial class ItemGenerator
    {
        public const int MaxSockets = 3;

        public static bool CanCraft(ItemData item, CurrencyOrbId orb)
        {
            if (ItemData.IsEmpty(item)) return false;
            return orb switch
            {
                CurrencyOrbId.Transmutation => item.Rarity == Rarity.Common,
                CurrencyOrbId.Alteration or CurrencyOrbId.Regal => item.Rarity == Rarity.Magic,
                CurrencyOrbId.Chaos => item.Rarity == Rarity.Rare,
                CurrencyOrbId.Exalted => item.Rarity == Rarity.Rare && item.Affixes.Count < 6,
                CurrencyOrbId.SocketChisel => item.Sockets < MaxSockets,
                CurrencyOrbId.Essence => item.Rarity <= Rarity.Rare,
                _ => false
            };
        }

        public bool Craft(CharacterState hero, int bagIndex, CurrencyOrbId orb, EssenceType essence = EssenceType.Ember)
        {
            if ((uint)bagIndex >= hero.Inventory.Count || (uint)orb >= hero.Currency.Length ||
                hero.Currency[(int)orb] <= 0 || (orb == CurrencyOrbId.Essence && (uint)essence > (uint)EssenceType.Storm)) return false;
            var item = hero.Inventory[bagIndex];
            if (!CanCraft(item, orb)) return false;
            switch (orb)
            {
                case CurrencyOrbId.Transmutation:
                case CurrencyOrbId.Alteration:
                    Reroll(item, Rarity.Magic);
                    break;
                case CurrencyOrbId.Regal:
                    item.Rarity = Rarity.Rare;
                    Fill(item, 3);
                    RareTitle(item);
                    break;
                case CurrencyOrbId.Chaos:
                    Reroll(item, Rarity.Rare);
                    break;
                case CurrencyOrbId.Exalted:
                    Fill(item, item.Affixes.Count + 1);
                    break;
                case CurrencyOrbId.SocketChisel:
                    // Etched gear sockets provide a permanent bonus independent of active skill links.
                    item.Sockets++;
                    item.BaseStats.MaxWard += 5;
                    item.BaseStats.DamagePercent += 2;
                    break;
                case CurrencyOrbId.Essence:
                    Reroll(item, Rarity.Rare, essence switch
                    {
                        EssenceType.Ember => StatId.FireDamage,
                        EssenceType.Rime => StatId.ColdDamage,
                        _ => StatId.LightningDamage
                    });
                    break;
            }
            hero.Currency[(int)orb]--;
            return true;
        }

        public bool Salvage(CharacterState hero, int index)
        {
            if (hero == null || (uint)index >= hero.Inventory.Count) return false;
            var item = hero.Inventory[index];
            if (ItemData.IsEmpty(item) || item.Locked) return false;
            hero.Inventory.RemoveAt(index);
            ApplySalvageRewards(hero, item);
            return true;
        }

        static bool MatchesSalvageBulk(ItemData item, Rarity maxRarity) =>
            !ItemData.IsEmpty(item) && !item.Locked && item.Rarity <= maxRarity;

        public static int CountSalvageBulk(CharacterState hero, Rarity maxRarity)
        {
            if (hero == null) return 0;
            int count = 0;
            foreach (var item in hero.Inventory)
                if (MatchesSalvageBulk(item, maxRarity)) count++;
            return count;
        }

        public (int count, int scrap, int dust, int crystals) SalvageBulk(CharacterState hero, Rarity maxRarity)
        {
            if (hero == null) return (0, 0, 0, 0);
            int count = 0;
            int startScrap = hero.Scrap, startDust = hero.ArcaneDust, startCrystals = hero.VeiledCrystals;
            for (int i = 0; i < hero.Inventory.Count; i++)
            {
                var item = hero.Inventory[i];
                if (!MatchesSalvageBulk(item, maxRarity)) continue;
                count++;
                ApplySalvageRewards(hero, item);
            }
            if (count == 0) return (0, 0, 0, 0);
            hero.Inventory.RemoveAll(item => MatchesSalvageBulk(item, maxRarity));
            InventoryService.DeliverPending(hero);
            return (count, hero.Scrap - startScrap, hero.ArcaneDust - startDust, hero.VeiledCrystals - startCrystals);
        }

        void ApplySalvageRewards(CharacterState hero, ItemData item)
        {
            int quality = (int)item.Rarity;
            hero.Scrap = Credit(hero.Scrap, 1 + item.Level / 5 + quality);
            hero.ArcaneDust = Credit(hero.ArcaneDust, quality);
            hero.VeiledCrystals = Credit(hero.VeiledCrystals, Mathf.Max(0, quality - 1));
            int orb = rng.Range(0, GameLimits.CurrencyTypes);
            hero.Currency[orb] = Credit(hero.Currency[orb], 1 + quality / 3);
        }

        static int Credit(int current, int amount) => Mathf.Min(current, int.MaxValue - amount) + amount;

        public List<ItemData> VendorStock(int level)
        {
            var stock = new List<ItemData>();
            for (int i = 0; i < GameLimits.EquipmentSlots; ++i)
                stock.Add(Generate(level, rng.Chance(.25f) ? Rarity.Rare : Rarity.Magic, (Slot)i));
            return stock;
        }

        public static int GamblePrice(CharacterState hero) => 30 + 5 * hero.Level;

        public bool Gamble(CharacterState hero, Slot slot)
        {
            int price = GamblePrice(hero);
            if ((uint)slot >= GameLimits.EquipmentSlots || hero.Gold < price || hero.Inventory.Count >= InventoryService.Capacity(hero)) return false;
            float roll = rng.NextFloat();
            var rarity = roll < .08f ? Rarity.Legendary : roll < .15f && slot >= Slot.Helm && slot <= Slot.Boots ?
                Rarity.Set : roll < .5f ? Rarity.Rare : Rarity.Magic;
            if (!InventoryService.TryAdd(hero, Generate(hero.Level, rarity, slot))) return false;
            hero.Gold -= price;
            return true;
        }

        public WaystoneData Waystone(int tier)
        {
            tier = Mathf.Clamp(tier, 1, GameLimits.MaxTier);
            var stone = new WaystoneData { Tier = tier, Seed = unchecked((int)rng.NextUInt()) };
            var pool = new List<WaystoneModifier>((WaystoneModifier[])System.Enum.GetValues(typeof(WaystoneModifier)));
            int count = 1 + (tier - 1) / 5 + rng.Range(0, 2);
            for (int i = 0; i < count; i++)
            {
                int index = rng.Range(0, pool.Count);
                stone.Modifiers.Add(pool[index]);
                pool.RemoveAt(index);
            }
            stone.ItemQuantityPercent = tier * 3 + count * 10;
            stone.ItemRarityPercent = tier * 5 + count * 15;
            return stone;
        }

        public bool CraftWaystone(CharacterState hero, int tier)
        {
            if (tier < 1 || tier > GameLimits.MaxTier || hero.Scrap < 3 * tier ||
                hero.ArcaneDust < tier || hero.VeiledCrystals < tier - 1) return false;
            hero.Waystones.Add(Waystone(tier));
            hero.Scrap -= 3 * tier;
            hero.ArcaneDust -= tier;
            hero.VeiledCrystals -= tier - 1;
            return true;
        }

        public bool RerollWaystone(CharacterState hero, int index)
        {
            if ((uint)index >= hero.Waystones.Count || hero.Currency[(int)CurrencyOrbId.Chaos] < 1) return false;
            hero.Waystones[index] = Waystone(hero.Waystones[index].Tier);
            hero.Currency[(int)CurrencyOrbId.Chaos]--;
            return true;
        }
    }
}
