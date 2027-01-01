using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Items
{
    public sealed partial class ItemGenerator
    {
        readonly DeterministicRng rng;
        public ItemGenerator(int seed) => rng = new DeterministicRng(seed);
        public int State => rng.State;

        static readonly WeaponType[] MainHandWeapons = { WeaponType.Greatsword, WeaponType.Axe, WeaponType.Warhammer, WeaponType.Dagger, WeaponType.Staff, WeaponType.Wand };
        static readonly string[] Roots = { "Ash", "Crow", "Mourning", "Hollow", "Dawn", "Sable", "Rift", "Wolf", "Fallen", "Void" };
        static readonly string[] Ends = { "Oath", "Talon", "Gaze", "Wrath", "Grasp", "Whisper", "Bind", "Tear", "Mark", "Fang" };
        static readonly string[] Bases = { "Blade", "Guard", "Crown", "Hauberk", "Grips", "Treads", "Sash", "Pendant", "Band", "Signet" };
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
            (StatId.ItemRarityPercent, "Fortune", 7)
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
                Slot.OffHand => rng.Chance(.33f) ? WeaponType.Dagger : rng.Chance(.5f) ? WeaponType.HeaterShield : WeaponType.TowerShield,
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
                Slot.MainHand => new StatBlock { Damage = 4 + level * 1.2f },
                Slot.OffHand when weapon == WeaponType.Dagger => new StatBlock { CritChance = 3, Damage = 2 + level * .4f },
                Slot.OffHand => new StatBlock { BlockChance = weapon == WeaponType.TowerShield ? 20 : 15, Armor = 15 + level * 3 },
                Slot.Helm => new StatBlock { MaxWard = 5 + level },
                Slot.Chest => new StatBlock { Armor = 20 + level * 5 },
                Slot.Gloves => new StatBlock { AttackSpeedPercent = 3 + level * .2f },
                Slot.Boots => new StatBlock { MoveSpeedPercent = 4 + level * .1f },
                Slot.Belt => new StatBlock { MaxLife = 10 + level * 2 },
                Slot.Amulet => new StatBlock { MaxMana = 8 + level },
                _ => new StatBlock { DamagePercent = 3 + level * .25f }
            };
            return new ItemData
            {
                Id = Guid.NewGuid().ToString("N"), Level = level, Slot = slot, Weapon = weapon, BaseStats = stats,
                Name = weapon == WeaponType.None ? Bases[(int)slot] : weapon.ToString()
            };
        }

        public static void EquipStarter(CharacterState hero)
        {
            var main = hero.Class switch { Class.Vanguard => WeaponType.Axe, Class.Spellweaver => WeaponType.Staff, _ => WeaponType.Dagger };
            hero.Equipment[(int)Slot.MainHand] ??= BaseItem(1, Slot.MainHand, main);
            if (hero.Class == Class.Vanguard && !hero.Equipment[(int)Slot.MainHand].Weapon.IsTwoHanded())
                hero.Equipment[(int)Slot.OffHand] ??= BaseItem(1, Slot.OffHand, WeaponType.HeaterShield);
            else if (hero.Class == Class.Shadowblade && !hero.Equipment[(int)Slot.MainHand].Weapon.IsTwoHanded())
                hero.Equipment[(int)Slot.OffHand] ??= BaseItem(1, Slot.OffHand, WeaponType.Dagger);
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
                    Fill(item, rng.Range(3, 7));
                    RareTitle(item);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(rarity));
            }
        }

        void RareTitle(ItemData item) => item.Name = Roots[rng.Range(0, Roots.Length)] + " " + Ends[rng.Range(0, Ends.Length)];

        void Fill(ItemData item, int total)
        {
            while (item.Affixes.Count < total)
            {
                int index = rng.Range(0, Rolls.Length);
                while (item.Affixes.Exists(a => a.Stat == Rolls[index].stat)) index = (index + 1) % Rolls.Length;
                AddAffix(item, index);
            }
        }

        void AddAffix(ItemData item, int index)
        {
            var roll = Rolls[index];
            int tier = 1 + (item.Level - 1) / 10;
            float value = roll.scale * (1 + (tier - 1) * .45f) * (.8f + rng.NextFloat() * .4f);
            item.Affixes.Add(new AffixData
            {
                Name = roll.name, Stat = roll.stat, Tier = tier, IsPrefix = item.Affixes.Count % 2 == 0,
                Value = Mathf.Round(value * 100) / 100
            });
        }
    }
}
