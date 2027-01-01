using Ashenfall.Core;
using System.Collections.Generic;

namespace Ashenfall.Items
{
    public sealed class Relic
    {
        public readonly LegendaryPower Power;
        public readonly string Name, Lore;
        public readonly Slot Slot;
        public readonly WeaponType Weapon;

        public Relic(LegendaryPower power, string name, string lore, Slot slot, WeaponType weapon = WeaponType.None)
        {
            Power = power;
            Name = name;
            Lore = lore;
            Slot = slot;
            Weapon = weapon;
        }
    }

    public static class ItemCatalog
    {
        public static readonly IReadOnlyList<Relic> Relics = new Relic[]
        {
            new(LegendaryPower.MagmaWaveOnSlam, "Caldera Bell", "Brom struck the mountain once. The valley still rings.", Slot.MainHand, WeaponType.Warhammer),
            new(LegendaryPower.ChainLightningOnCrit, "Storm Scribe", "Its signature forks across the sky.", Slot.MainHand, WeaponType.Wand),
            new(LegendaryPower.FrostNovaOnParry, "Winter's Answer", "The last guard at Frostspire took a hundred men into the ice.", Slot.OffHand, WeaponType.TowerShield),
            new(LegendaryPower.FireTrailOnDash, "Kilnwalkers", "The potter escaped. Her footprints kept the kiln alive.", Slot.Boots),
            new(LegendaryPower.CorpseExplosionOnKill, "Pallbearer's Due", "Bury me where my enemies stand.", Slot.MainHand, WeaponType.Axe),
            new(LegendaryPower.ManaShield, "Azure Debt", "A thread of thought mends each rent in the silk.", Slot.Chest),
            new(LegendaryPower.ExtraBoneSentinel, "Twins of Marrow", "Two names share the same headstone.", Slot.MainHand, WeaponType.Staff),
            new(LegendaryPower.SplitArrowsOnCrit, "Swallowtail", "One shadow leaves the hand. Two find the mark.", Slot.MainHand, WeaponType.Dagger),
            new(LegendaryPower.IgniteOnHit, "Cinder Vow", "A coal from the first hearth rests beneath the seal.", Slot.RingLeft),
            new(LegendaryPower.PoisonOnCrit, "Widow's Kiss", "A single green drop adorned the wedding cake.", Slot.OffHand, WeaponType.Dagger),
            new(LegendaryPower.BleedOnMelee, "Red Thread", "The tailor stitched a road from the gate to the throne.", Slot.MainHand, WeaponType.Greatsword),
            new(LegendaryPower.ShockOnBlock, "Copper Reprisal", "Hammered from a cathedral lightning rod.", Slot.OffHand, WeaponType.HeaterShield),
            new(LegendaryPower.FreezeOnCrit, "Still Hour", "At midnight the watchmaker held her breath forever.", Slot.Amulet),
            new(LegendaryPower.LeechOnKill, "Grave Harvest", "The roots drink deep in the catacombs.", Slot.Gloves),
            new(LegendaryPower.WardOnHit, "Vault of Stars", "Each blow lights another star above the visor.", Slot.Helm),
            new(LegendaryPower.ManaOnKill, "Blue Tithe", "The drowned priests collected a thought from each soul.", Slot.RingRight),
            new(LegendaryPower.ExtraProjectile, "Horizon Stitch", "The seamstress threaded two needles with one glance.", Slot.Gloves),
            new(LegendaryPower.ExtraChain, "Pilgrim's Circuit", "Each silver link remembers a wayward shrine.", Slot.Belt),
            new(LegendaryPower.AreaOnSlam, "Fault Crown", "The king wore the weight of the continent.", Slot.Helm),
            new(LegendaryPower.EchoOnCast, "Second Voice", "Listen close for the choir under the well.", Slot.Amulet),
            new(LegendaryPower.PhasingOnDash, "Veil Slippers", "The jailer found only a pair of empty shackles.", Slot.Boots),
            new(LegendaryPower.FlaskOnCrit, "Distiller's Secret", "A keen edge draws out the rarest vintage.", Slot.Belt),
            new(LegendaryPower.Thorns, "Briar Citadel", "A rose grew through every arrow slit.", Slot.Chest),
            new(LegendaryPower.MaxResistances, "Last Light", "Four flames bend away from the lantern keeper.", Slot.RingRight)
        };

        public static readonly IReadOnlyList<string> Sets = new[] { "Emberguard", "Starweave", "Night Hunt" };
        public static readonly IReadOnlyList<Slot> Pieces = new[] { Slot.Helm, Slot.Chest, Slot.Gloves, Slot.Boots };

        public static int CountSet(CharacterState hero, string set)
        {
            int count = 0;
            foreach (Slot slot in Pieces)
            {
                var item = hero.Equipment[(int)slot];
                if (!ItemData.IsEmpty(item) && item.Rarity == Rarity.Set && item.SetId == set) count++;
            }
            return count;
        }

        public static StatBlock SetBonus(string set, int count)
        {
            if (count < 2) return default;
            bool full = count >= 4;
            return set switch
            {
                "Emberguard" => new StatBlock { Armor = 100, MaxLife = 45, MeleePhysicalPercent = full ? 65 : 0, BlockChance = full ? 15 : 0 },
                "Starweave" => new StatBlock { MaxWard = 60, MaxMana = 35, SpellDamagePercent = full ? 65 : 0, CastSpeedPercent = full ? 25 : 0 },
                "Night Hunt" => new StatBlock { Evasion = 100, CritChance = 8, CritMultiplier = full ? .8f : 0, AttackSpeedPercent = full ? 25 : 0 },
                _ => default
            };
        }

        public static StatBlock EquipmentStats(CharacterState hero)
        {
            StatBlock result = default;
            foreach (var item in hero.Equipment)
                if (!ItemData.IsEmpty(item)) result += item.TotalStats();
            foreach (var set in Sets) result += SetBonus(set, CountSet(hero, set));
            if (hero.HasPower(LegendaryPower.MaxResistances)) result.ResistanceCap += 5;
            return result;
        }
    }
}
