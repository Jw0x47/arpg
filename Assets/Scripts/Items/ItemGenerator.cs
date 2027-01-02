using System;
using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Items
{
    public sealed partial class ItemGenerator
    {
        readonly DeterministicRng rng;
        public ItemGenerator(int seed) => rng = new DeterministicRng(seed);
        public int State => rng.State;

        static readonly WeaponType[] MainHandWeapons = { WeaponType.Greatsword, WeaponType.Axe, WeaponType.Warhammer, WeaponType.Dagger, WeaponType.Wand };
        static readonly string[] Roots = { "Ash", "Crow", "Mourning", "Hollow", "Dawn", "Sable", "Rift", "Wolf", "Fallen", "Void" };
        static readonly string[] Ends = { "Oath", "Talon", "Gaze", "Wrath", "Grasp", "Whisper", "Bind", "Tear", "Mark", "Fang" };
        static readonly string[] Bases = { "Blade", "Shield", "Crown", "Hauberk", "Grips", "Treads", "Pendant", "Signet", "Satchel", "Lodestone" };
        static readonly (StatId stat, string name, float scale)[] Rolls =
        {
            (StatId.Strength, "Titan", 4), (StatId.Dexterity, "Fox", 4), (StatId.Intelligence, "Scholar", 4),
            (StatId.MaxLife, "Vitality", 13), (StatId.MaxMana, "Clarity", 9), (StatId.MaxWard, "Shelter", 11),
            (StatId.Armor, "Iron", 21), (StatId.Evasion, "Mist", 20), (StatId.BlockChance, "Vigil", 2),
            (StatId.FireResistance, "Cinders", 6), (StatId.ColdResistance, "Thaw", 6),
            (StatId.LightningResistance, "Copper", 6), (StatId.ChaosResistance, "Purity", 5),
            (StatId.Damage, "Cruelty", 3), (StatId.MeleePhysicalPercent, "Brutality", 6),
            (StatId.SpellDamagePercent, "Sorcery", 6), (StatId.DamagePercent, "Wrath", 5),
            (StatId.AttackSpeedPercent, "Fury", 3), (StatId.CastSpeedPercent, "Whispers", 3),
            (StatId.MoveSpeedPercent, "Haste", 2), (StatId.CritChance, "Focus", 1.5f),
            (StatId.CritMultiplier, "Precision", .09f), (StatId.LifeLeech, "Hunger", .6f),
            (StatId.LifeRegen, "Mending", 1), (StatId.ManaRegen, "Flow", 1),
            (StatId.FireDamage, "Ember", 3), (StatId.ColdDamage, "Rime", 3),
            (StatId.LightningDamage, "Storm", 3), (StatId.ChaosDamage, "Decay", 3),
            (StatId.AreaPercent, "Reach", 4), (StatId.CooldownRecoveryPercent, "Time", 3),
            (StatId.ItemRarityPercent, "Fortune", 7), (StatId.InventorySlots, "Pockets", 0),
            (StatId.PickupRadius, "Attraction", .65f), (StatId.PlunderBonusPercent, "Plunder", 8)
        };

        public ItemData RollDrop(int level, MonsterRank rank, float rarityBonus = 0, bool guardian = false)
        {
            if (guardian)
                return Generate(level, rng.Chance(Mathf.Clamp(.25f + rarityBonus / 1000, .25f, .65f)) ? Rarity.Mythic : Rarity.Legendary);

            float roll = rng.NextFloat() * 100 / (1 + Mathf.Clamp(rarityBonus, 0, 500) / 100);
            roll *= rank switch { MonsterRank.Boss => .08f, MonsterRank.Rare => .25f, MonsterRank.Champion => .55f, _ => 1 };
            return Generate(level, roll < 2 ? Rarity.Legendary : roll < 4 ? Rarity.Set :
                roll < 18 ? Rarity.Rare : roll < 50 ? Rarity.Magic : Rarity.Common);
        }

        public ItemData Generate(int level, Rarity rarity, Slot? slot = null)
        {
            if (rarity is Rarity.Legendary or Rarity.Mythic)
            {
                // Sample uniformly among eligible relics. Scanning from a random catalog
                // offset heavily favored the first two-handed weapon after a long gap.
                if (!slot.HasValue)
                    return Legendary(level, ItemCatalog.Relics[rng.Range(0, ItemCatalog.Relics.Count)].Power, rarity == Rarity.Mythic);
                int count = 0;
                foreach (var relic in ItemCatalog.Relics)
                    if (relic.Slot == slot) count++;
                if (count == 0) throw new ArgumentOutOfRangeException(nameof(slot));
                int pick = rng.Range(0, count);
                foreach (var relic in ItemCatalog.Relics)
                    if (relic.Slot == slot && pick-- == 0)
                        return Legendary(level, relic.Power, rarity == Rarity.Mythic);
                throw new ArgumentOutOfRangeException(nameof(slot));
            }
            if (rarity == Rarity.Set)
                return SetPiece(level, rng.Range(0, ItemCatalog.Sets.Count), slot ?? ItemCatalog.Pieces[rng.Range(0, ItemCatalog.Pieces.Count)]);

            Slot target = slot ?? (Slot)rng.Range(0, GameLimits.EquipmentSlots);
            var weapon = target switch
            {
                Slot.MainHand => MainHandWeapons[rng.Range(0, MainHandWeapons.Length)],
                Slot.OffHand => rng.Chance(.55f) ? WeaponType.HeaterShield : WeaponType.TowerShield,
                _ => WeaponType.None
            };
            var item = BaseItem(level, target, weapon);
            Reroll(item, rarity);
            return item;
        }

        public ItemData Legendary(int level, LegendaryPower power, bool mythic = false)
        {
            var relic = ItemCatalog.Relics[(int)power];
            var item = BaseItem(level, relic.Slot, relic.Weapon);
            item.Name = (mythic ? "Astral " : "") + relic.Name;
            item.Lore = relic.Lore;
            item.Rarity = mythic ? Rarity.Mythic : Rarity.Legendary;
            item.Powers.Add(power);
            if (mythic)
            {
                int second = rng.Range(0, ItemCatalog.Relics.Count - 1);
                if (second >= (int)power) second++;
                item.Powers.Add(ItemCatalog.Relics[second].Power);
            }
            if (item.Slot == Slot.Bag)
                item.BaseStats.InventorySlots = Mathf.Min(40, item.BaseStats.InventorySlots + 8);
            Fill(item, mythic ? 6 : rng.Range(4, 7));
            return item;
        }

        public ItemData SetPiece(int level, int setIndex, Slot slot)
        {
            if (slot < Slot.Helm || slot > Slot.Boots) throw new ArgumentOutOfRangeException(nameof(slot));
            var item = BaseItem(level, slot);
            item.SetId = ItemCatalog.Sets[setIndex];
            item.Name = item.SetId + " " + Bases[(int)slot];
            item.Rarity = Rarity.Set;
            Fill(item, 4);
            return item;
        }

        // GUID identity is independent of the seeded loot stream, including across shared save slots.
        static ItemData BaseItem(int level, Slot slot, WeaponType weapon = WeaponType.None)
        {
            level = Mathf.Clamp(level, 1, GameLimits.MaxLevel + GameLimits.MaxTier);
            var stats = slot switch
            {
                Slot.MainHand when weapon == WeaponType.Wand => new StatBlock
                {
                    Damage = 1.5f + level * .35f, SpellDamagePercent = 18 + level * 1.4f,
                    CooldownRecoveryPercent = 8 + level * .35f, ManaRegen = 1.5f + level * .12f
                },
                Slot.MainHand when weapon.IsTwoHanded() => new StatBlock { Damage = 6 + level * 1.6f },
                Slot.MainHand when weapon == WeaponType.Dagger => new StatBlock { Damage = 3.6f + level * 1.05f, CritChance = 4 },
                Slot.MainHand => new StatBlock { Damage = 4.2f + level * 1.25f },
                Slot.OffHand when weapon == WeaponType.TowerShield => new StatBlock
                {
                    BlockChance = 32 + Mathf.Min(18, level / 3), Armor = 30 + level * 5
                },
                Slot.OffHand => new StatBlock
                {
                    BlockChance = 22 + Mathf.Min(13, level / 4), Armor = 16 + level * 3, MaxWard = 6 + level
                },
                Slot.Helm => new StatBlock { Armor = 10 + level * 2, MaxLife = 8 + level * 2 },
                Slot.Chest => new StatBlock { Armor = 22 + level * 5, MaxLife = 12 + level * 3 },
                Slot.Gloves => new StatBlock { Armor = 8 + level * 2, AttackSpeedPercent = 4 + level * .2f },
                Slot.Boots => new StatBlock { Armor = 8 + level * 2, MoveSpeedPercent = 5 + level * .15f },
                Slot.Amulet => new StatBlock { MaxLife = 10 + level * 2, SpellDamagePercent = 5 + level * .3f },
                Slot.Ring => new StatBlock { DamagePercent = 5 + level * .3f },
                Slot.Bag => new StatBlock { InventorySlots = Mathf.Clamp(8 + (level / 4) * 4, 8, 40) },
                Slot.Magnet => new StatBlock { PickupRadius = Mathf.Round((1.4f + Mathf.Min(4.1f, level * .09f)) * 10f) / 10f },
                _ => throw new ArgumentOutOfRangeException(nameof(slot))
            };
            return new ItemData
            {
                Id = Guid.NewGuid().ToString("N"), Level = level, Slot = slot, Weapon = weapon, BaseStats = stats,
                Name = weapon == WeaponType.None ? Bases[(int)slot] : weapon.ToString()
            };
        }

        public static void EquipStarter(CharacterState hero)
        {
            hero.Equipment[(int)Slot.MainHand] ??= BaseItem(1, Slot.MainHand, WeaponType.Axe);
            if (!hero.Equipment[(int)Slot.MainHand].Weapon.IsTwoHanded())
                hero.Equipment[(int)Slot.OffHand] ??= BaseItem(1, Slot.OffHand, WeaponType.HeaterShield);
            hero.Equipment[(int)Slot.Chest] ??= BaseItem(1, Slot.Chest);
            InventoryService.ResolveHands(hero);
        }

        void Reroll(ItemData item, Rarity rarity, StatId? guaranteed = null)
        {
            item.Affixes.Clear();
            item.Rarity = rarity;
            if (guaranteed.HasValue) AddAffix(item, Array.FindIndex(Rolls, a => a.stat == guaranteed));
            switch (rarity)
            {
                case Rarity.Common: break;
                case Rarity.Magic:
                    Fill(item, rng.Range(1, 3));
                    item.Name = item.Affixes[0].Name + " " + (item.Weapon == WeaponType.None ? Bases[(int)item.Slot] : item.Weapon.ToString());
                    break;
                case Rarity.Rare:
                    Fill(item, item.Level < 10 ? rng.Range(2, 4) : item.Level < 22 ? rng.Range(3, 5) : rng.Range(4, 6));
                    RareTitle(item);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(rarity));
            }
        }

        void RareTitle(ItemData item) => item.Name = Roots[rng.Range(0, Roots.Length)] + " " + Ends[rng.Range(0, Ends.Length)];

        static readonly (StatId stat, int level)[] MagnetAffixes =
        {
            (StatId.PickupRadius, 1), (StatId.ItemRarityPercent, 1), (StatId.PlunderBonusPercent, 1),
            (StatId.MoveSpeedPercent, 1),
            (StatId.CooldownRecoveryPercent, 10), (StatId.MaxWard, 10), (StatId.LifeRegen, 10),
        };

        static readonly (StatId stat, int level)[] BagAffixes =
        {
            (StatId.InventorySlots, 1), (StatId.MoveSpeedPercent, 1), (StatId.MaxLife, 1),
            (StatId.CooldownRecoveryPercent, 1),
            (StatId.LifeRegen, 10), (StatId.ManaRegen, 10), (StatId.Armor, 10),
        };

        static readonly (StatId stat, int level)[] WandAffixes =
        {
            (StatId.SpellDamagePercent, 1), (StatId.CastSpeedPercent, 1), (StatId.CooldownRecoveryPercent, 1),
            (StatId.MaxMana, 8), (StatId.ManaRegen, 8),
            (StatId.CritChance, 10), (StatId.FireDamage, 10), (StatId.ColdDamage, 10),
            (StatId.LightningDamage, 10),
            (StatId.AreaPercent, 20), (StatId.CritMultiplier, 20),
        };

        static readonly (StatId stat, int level)[] MeleeAffixes =
        {
            (StatId.Damage, 1), (StatId.MeleePhysicalPercent, 1), (StatId.AttackSpeedPercent, 1),
            (StatId.MaxLife, 1),
            (StatId.CritChance, 10), (StatId.FireDamage, 10), (StatId.ColdDamage, 10),
            (StatId.LightningDamage, 10),
            (StatId.LifeLeech, 20), (StatId.CritMultiplier, 20), (StatId.AreaPercent, 20),
            (StatId.Strength, 22), (StatId.Dexterity, 22),
        };

        static readonly (StatId stat, int level)[] ShieldAffixes =
        {
            (StatId.BlockChance, 1), (StatId.Armor, 1), (StatId.MaxLife, 1),
            (StatId.LifeRegen, 1),
            (StatId.MaxWard, 10), (StatId.FireResistance, 10), (StatId.ColdResistance, 10),
            (StatId.LightningResistance, 10),
            (StatId.ChaosResistance, 22), (StatId.Strength, 22), (StatId.Intelligence, 22),
        };

        static readonly (StatId stat, int level)[] ArmorAffixes =
        {
            (StatId.MaxLife, 1), (StatId.Armor, 1), (StatId.Evasion, 1),
            (StatId.LifeRegen, 1),
            (StatId.MaxWard, 10), (StatId.MaxMana, 10), (StatId.CooldownRecoveryPercent, 10),
            (StatId.FireResistance, 10), (StatId.ColdResistance, 10), (StatId.LightningResistance, 10),
            (StatId.ChaosResistance, 22), (StatId.AreaPercent, 22), (StatId.Strength, 22),
            (StatId.Dexterity, 22), (StatId.Intelligence, 22),
        };

        static readonly (StatId stat, int level)[] JewelryAffixes =
        {
            (StatId.MaxLife, 1), (StatId.DamagePercent, 1), (StatId.SpellDamagePercent, 1),
            (StatId.LifeRegen, 1), (StatId.AttackSpeedPercent, 1), (StatId.CastSpeedPercent, 1),
            (StatId.MaxMana, 10), (StatId.ManaRegen, 10), (StatId.CooldownRecoveryPercent, 10),
            (StatId.CritChance, 10), (StatId.FireDamage, 10), (StatId.ColdDamage, 10),
            (StatId.LightningDamage, 10), (StatId.FireResistance, 10), (StatId.ColdResistance, 10),
            (StatId.LightningResistance, 10),
            (StatId.CritMultiplier, 22), (StatId.LifeLeech, 22), (StatId.ChaosDamage, 22),
            (StatId.ChaosResistance, 22), (StatId.Strength, 22), (StatId.Dexterity, 22),
            (StatId.Intelligence, 22),
        };

        static int AffixLevel(ItemData item, StatId stat)
        {
            if (item.Slot == Slot.Boots && stat == StatId.MoveSpeedPercent ||
                item.Slot == Slot.Gloves && stat is StatId.AttackSpeedPercent or StatId.CastSpeedPercent) return 1;
            var pool = item.Slot switch
            {
                Slot.Magnet => MagnetAffixes,
                Slot.Bag => BagAffixes,
                Slot.MainHand when item.Weapon == WeaponType.Wand => WandAffixes,
                Slot.MainHand => MeleeAffixes,
                Slot.OffHand => ShieldAffixes,
                Slot.Amulet or Slot.Ring => JewelryAffixes,
                _ => ArmorAffixes
            };
            foreach (var entry in pool)
                if (entry.stat == stat) return entry.level;
            return 0;
        }

        static bool SafeFallback(StatId stat) =>
            stat is StatId.MaxLife or StatId.MaxMana or StatId.Armor or StatId.Evasion or
                StatId.LifeRegen or StatId.ManaRegen or StatId.MoveSpeedPercent or StatId.CooldownRecoveryPercent;

        void Fill(ItemData item, int total)
        {
            if (item.Affixes.Count >= total) return;
            var eligible = new List<int>();
            var higherTiers = new SortedDictionary<int, List<int>>();
            var fallback = new List<int>();
            for (int i = 0; i < Rolls.Length; i++)
            {
                var stat = Rolls[i].stat;
                if (item.Affixes.Exists(a => a.Stat == stat) ||
                    stat == StatId.InventorySlots && item.BaseStats.InventorySlots >= 40) continue;
                int level = AffixLevel(item, stat);
                if (level > 0 && level <= item.Level) eligible.Add(i);
                else if (level > 0)
                {
                    if (!higherTiers.TryGetValue(level, out var tier))
                        higherTiers.Add(level, tier = new List<int>());
                    tier.Add(i);
                }
                else if (SafeFallback(stat)) fallback.Add(i);
            }
            FillFrom(item, total, eligible);
            foreach (var tier in higherTiers.Values) FillFrom(item, total, tier);
            FillFrom(item, total, fallback);
        }

        void FillFrom(ItemData item, int total, List<int> pool)
        {
            while (item.Affixes.Count < total && pool.Count > 0)
            {
                int index = rng.Range(0, pool.Count);
                AddAffix(item, pool[index]);
                pool.RemoveAt(index);
            }
        }

        void AddAffix(ItemData item, int index)
        {
            var roll = Rolls[index];
            int tier = 1 + (item.Level - 1) / 10;
            float value = roll.scale * (1 + (tier - 1) * .45f) * (.8f + rng.NextFloat() * .4f);
            if (roll.stat == StatId.InventorySlots)
                value = Mathf.Min(rng.Range(4, 13), 40 - item.BaseStats.InventorySlots);
            if (item.Weapon == WeaponType.Wand && roll.stat is StatId.SpellDamagePercent or StatId.CastSpeedPercent or
                StatId.CooldownRecoveryPercent or StatId.MaxMana or StatId.ManaRegen) value *= 2.5f;
            item.Affixes.Add(new AffixData
            {
                Name = roll.name, Stat = roll.stat, Tier = tier, IsPrefix = item.Affixes.Count % 2 == 0,
                Value = Mathf.Round(value * 100) / 100
            });
        }
    }
}
