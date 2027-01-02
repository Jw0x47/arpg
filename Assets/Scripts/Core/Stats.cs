using System;
using UnityEngine;

namespace Ashenfall.Core
{
    public enum StatId
    {
        Strength,
        Dexterity,
        Intelligence,
        MaxLife,
        MaxMana,
        MaxWard,
        Armor,
        Evasion,
        BlockChance,
        FireResistance,
        ColdResistance,
        LightningResistance,
        ChaosResistance,
        ResistanceCap,
        Damage,
        MeleePhysicalPercent,
        SpellDamagePercent,
        DamagePercent,
        AttackSpeedPercent,
        CastSpeedPercent,
        MoveSpeedPercent,
        CritChance,
        CritMultiplier,
        LifeLeech,
        LifeRegen,
        ManaRegen,
        FireDamage,
        ColdDamage,
        LightningDamage,
        ChaosDamage,
        AreaPercent,
        CooldownRecoveryPercent,
        ItemRarityPercent,
        InventorySlots,
        PickupRadius,
        PlunderBonusPercent,
    }

    // Additive bonuses. Chance, resistance, leech and percent fields use percentage points.
    // CritMultiplier is a direct factor (1.5 means 150% total damage on crit).
    [Serializable]
    public struct StatBlock
    {
        public float Strength;
        public float Dexterity;
        public float Intelligence;
        public float MaxLife;
        public float MaxMana;
        public float MaxWard;
        public float Armor;
        public float Evasion;
        public float BlockChance;
        public float FireResistance;
        public float ColdResistance;
        public float LightningResistance;
        public float ChaosResistance;
        public float ResistanceCap;
        public float Damage;
        public float MeleePhysicalPercent;
        public float SpellDamagePercent;
        public float DamagePercent;
        public float AttackSpeedPercent;
        public float CastSpeedPercent;
        public float MoveSpeedPercent;
        public float CritChance;
        public float CritMultiplier;
        public float LifeLeech;
        public float LifeRegen;
        public float ManaRegen;
        public float FireDamage;
        public float ColdDamage;
        public float LightningDamage;
        public float ChaosDamage;
        public float AreaPercent;
        public float CooldownRecoveryPercent;
        public float ItemRarityPercent;
        public float InventorySlots;
        public float PickupRadius;
        public float PlunderBonusPercent;

        public static StatBlock Baseline => new StatBlock
        {
            MaxLife = 100, MaxMana = 50, Damage = 10, LifeRegen = .35f,
            ResistanceCap = 75, CritChance = 5, CritMultiplier = 1.5f
        };

        public void Add(StatId id, float value)
        {
            switch (id)
            {
                case StatId.Strength: Strength += value; break;
                case StatId.Dexterity: Dexterity += value; break;
                case StatId.Intelligence: Intelligence += value; break;
                case StatId.MaxLife: MaxLife += value; break;
                case StatId.MaxMana: MaxMana += value; break;
                case StatId.MaxWard: MaxWard += value; break;
                case StatId.Armor: Armor += value; break;
                case StatId.Evasion: Evasion += value; break;
                case StatId.BlockChance: BlockChance += value; break;
                case StatId.FireResistance: FireResistance += value; break;
                case StatId.ColdResistance: ColdResistance += value; break;
                case StatId.LightningResistance: LightningResistance += value; break;
                case StatId.ChaosResistance: ChaosResistance += value; break;
                case StatId.ResistanceCap: ResistanceCap += value; break;
                case StatId.Damage: Damage += value; break;
                case StatId.MeleePhysicalPercent: MeleePhysicalPercent += value; break;
                case StatId.SpellDamagePercent: SpellDamagePercent += value; break;
                case StatId.DamagePercent: DamagePercent += value; break;
                case StatId.AttackSpeedPercent: AttackSpeedPercent += value; break;
                case StatId.CastSpeedPercent: CastSpeedPercent += value; break;
                case StatId.MoveSpeedPercent: MoveSpeedPercent += value; break;
                case StatId.CritChance: CritChance += value; break;
                case StatId.CritMultiplier: CritMultiplier += value; break;
                case StatId.LifeLeech: LifeLeech += value; break;
                case StatId.LifeRegen: LifeRegen += value; break;
                case StatId.ManaRegen: ManaRegen += value; break;
                case StatId.FireDamage: FireDamage += value; break;
                case StatId.ColdDamage: ColdDamage += value; break;
                case StatId.LightningDamage: LightningDamage += value; break;
                case StatId.ChaosDamage: ChaosDamage += value; break;
                case StatId.AreaPercent: AreaPercent += value; break;
                case StatId.CooldownRecoveryPercent: CooldownRecoveryPercent += value; break;
                case StatId.ItemRarityPercent: ItemRarityPercent += value; break;
                case StatId.InventorySlots: InventorySlots += value; break;
                case StatId.PickupRadius: PickupRadius += value; break;
                case StatId.PlunderBonusPercent: PlunderBonusPercent += value; break;
                default: throw new ArgumentOutOfRangeException(nameof(id));
            }
        }

        public static StatBlock operator +(StatBlock a, StatBlock b) => new StatBlock
        {
            Strength = a.Strength + b.Strength,
            Dexterity = a.Dexterity + b.Dexterity,
            Intelligence = a.Intelligence + b.Intelligence,
            MaxLife = a.MaxLife + b.MaxLife,
            MaxMana = a.MaxMana + b.MaxMana,
            MaxWard = a.MaxWard + b.MaxWard,
            Armor = a.Armor + b.Armor,
            Evasion = a.Evasion + b.Evasion,
            BlockChance = a.BlockChance + b.BlockChance,
            FireResistance = a.FireResistance + b.FireResistance,
            ColdResistance = a.ColdResistance + b.ColdResistance,
            LightningResistance = a.LightningResistance + b.LightningResistance,
            ChaosResistance = a.ChaosResistance + b.ChaosResistance,
            ResistanceCap = a.ResistanceCap + b.ResistanceCap,
            Damage = a.Damage + b.Damage,
            MeleePhysicalPercent = a.MeleePhysicalPercent + b.MeleePhysicalPercent,
            SpellDamagePercent = a.SpellDamagePercent + b.SpellDamagePercent,
            DamagePercent = a.DamagePercent + b.DamagePercent,
            AttackSpeedPercent = a.AttackSpeedPercent + b.AttackSpeedPercent,
            CastSpeedPercent = a.CastSpeedPercent + b.CastSpeedPercent,
            MoveSpeedPercent = a.MoveSpeedPercent + b.MoveSpeedPercent,
            CritChance = a.CritChance + b.CritChance,
            CritMultiplier = a.CritMultiplier + b.CritMultiplier,
            LifeLeech = a.LifeLeech + b.LifeLeech,
            LifeRegen = a.LifeRegen + b.LifeRegen,
            ManaRegen = a.ManaRegen + b.ManaRegen,
            FireDamage = a.FireDamage + b.FireDamage,
            ColdDamage = a.ColdDamage + b.ColdDamage,
            LightningDamage = a.LightningDamage + b.LightningDamage,
            ChaosDamage = a.ChaosDamage + b.ChaosDamage,
            AreaPercent = a.AreaPercent + b.AreaPercent,
            CooldownRecoveryPercent = a.CooldownRecoveryPercent + b.CooldownRecoveryPercent,
            ItemRarityPercent = a.ItemRarityPercent + b.ItemRarityPercent,
            InventorySlots = a.InventorySlots + b.InventorySlots,
            PickupRadius = a.PickupRadius + b.PickupRadius,
            PlunderBonusPercent = a.PlunderBonusPercent + b.PlunderBonusPercent,
        };
    }

    public static class StatMath
    {
        // Apply once to the sum of raw base, equipment, passive and temporary stats.
        public static StatBlock Resolve(StatBlock raw)
        {
            raw.MaxLife = Mathf.Max(1, raw.MaxLife + raw.Strength * 2);
            raw.MeleePhysicalPercent += raw.Strength * .5f;
            raw.AttackSpeedPercent += raw.Dexterity * .2f;
            raw.CastSpeedPercent += raw.Dexterity * .2f;
            raw.Evasion += raw.Dexterity * 2;
            raw.CritChance = Mathf.Clamp(raw.CritChance + raw.Dexterity * .1f, 0, 100);
            raw.MaxMana = Mathf.Max(0, raw.MaxMana + raw.Intelligence * 2);
            raw.SpellDamagePercent += raw.Intelligence * .5f;
            raw.ResistanceCap = Mathf.Clamp(raw.ResistanceCap, 0, 90);
            float elemental = raw.Intelligence * .1f;
            raw.FireResistance = Mathf.Min(raw.ResistanceCap, raw.FireResistance + elemental);
            raw.ColdResistance = Mathf.Min(raw.ResistanceCap, raw.ColdResistance + elemental);
            raw.LightningResistance = Mathf.Min(raw.ResistanceCap, raw.LightningResistance + elemental);
            raw.ChaosResistance = Mathf.Min(raw.ResistanceCap, raw.ChaosResistance);
            raw.BlockChance = Mathf.Clamp(raw.BlockChance, 0, 100);
            return raw;
        }

        // Returns a fraction in [0, 0.9]. A larger hit penetrates more armor.
        public static float ArmorReduction(float armor, float hit) =>
            armor <= 0 || hit <= 0 ? 0 : Mathf.Min(.9f, armor / (armor + 5 * hit));

        public static float Mitigate(float hit, Element element, StatBlock defense)
        {
            if (hit <= 0) return 0;
            if (element == Element.Physical) return hit * (1 - ArmorReduction(defense.Armor, hit));
            float resistance = element switch
            {
                Element.Fire => defense.FireResistance,
                Element.Cold => defense.ColdResistance,
                Element.Lightning => defense.LightningResistance,
                Element.Chaos => defense.ChaosResistance,
                _ => throw new ArgumentOutOfRangeException(nameof(element))
            };
            return hit * (1 - Mathf.Min(defense.ResistanceCap, resistance) * .01f);
        }

        // Keep entropy per defender, initially seeded in [0, 1).
        public static bool Block(float blockChance, ref float entropy)
        {
            entropy += Mathf.Min(.75f, Mathf.Max(0f, blockChance) * .01f);
            if (entropy < 1) return false;
            entropy -= 1;
            return true;
        }

        public static bool Evade(float evasion, float accuracy, ref float entropy)
        {
            if (evasion <= 0) return false;
            entropy += Mathf.Min(.95f, evasion / (evasion + Mathf.Max(0, accuracy)));
            if (entropy < 1) return false;
            entropy -= 1;
            return true;
        }
    }
}
