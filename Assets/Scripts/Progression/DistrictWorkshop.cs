using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Items;
using UnityEngine;

namespace Ashenfall.Progression
{
    // Persisted indices for crafting UI. Append only.
    public enum Product { Bag, Magnet, Weapon, Armor, Tonic, Elixir, Manual, Signature }

    public sealed class DistrictRecipe
    {
        public readonly Product Product;
        public readonly int Tier, Scrap, Dust, Crystal, Essence, Gold;
        // SealFaction indexes CharacterState.FactionSeals. -1 means the recipe needs no seals.
        public readonly int SealFaction, Seals;
        public readonly string Name, Detail;
        public readonly LegendaryPower Power;
        public int OrbCost => Tier == 3 && Product <= Product.Armor ? 1 : 0;
        public bool IsSignature => Product == Product.Signature;

        public DistrictRecipe(int tier, Product product, string name, string detail,
            int scrap, int dust, int crystal, int essence, int gold, LegendaryPower power = default,
            int sealFaction = -1, int seals = 0)
        {
            SealFaction = seals > 0 ? sealFaction : -1; Seals = seals > 0 ? seals : 0;
            Tier = tier; Product = product; Name = name; Detail = detail;
            Scrap = scrap; Dust = dust; Crystal = crystal; Essence = essence; Gold = gold; Power = power;
        }
    }

    public static class DistrictWorkshop
    {
        // Both the panel and the transaction read the same costs and unlock rules.
        public static readonly IReadOnlyList<DistrictRecipe> Recipes = new DistrictRecipe[]
        {
            new(1, Product.Bag, "Gatherer's bag", "Magic bag • At least 8 extra slots for gear and 8 for junk.", 6,0,0,0,10),
            new(1, Product.Magnet, "Copper lodestone", "Magic magnet • Draw in nearby drops from farther away.", 4,2,0,0,10),
            new(1, Product.Weapon, "Militia weapon", "Magic main hand • Roll an axe, hammer, dagger, sword or wand.", 6,1,0,0,15),
            new(1, Product.Armor, "Padded coat", "Magic chest • Armor and maximum life.", 5,0,0,1,10),
            new(1, Product.Tonic, "Rosehip tonic", "Brew 1 tonic • Restore 40% of maximum life when used.", 0,0,0,1,5),
            new(1, Product.Elixir, "Sage elixir", "Brew 1 elixir • Refill mana and ward when used.", 0,1,0,0,5),
            new(1, Product.Manual, "Journeyman's notes", "Study once • Gain 1 attribute point and access tier II at Artifice I.", 0,3,0,1,25),

            new(2, Product.Bag, "Merchant's pack", "Rare bag • At least 16 extra slots for gear and 16 for junk.", 12,4,1,0,35, sealFaction: 3, seals: 1),
            new(2, Product.Magnet, "Surveyor's needle", "Rare magnet • At least 2.1 m of extra pickup range.", 8,5,2,0,35, sealFaction: 4, seals: 1),
            new(2, Product.Weapon, "Guild weapon", "Rare main hand • Random weapon with additional affixes.", 14,3,2,0,40, sealFaction: 1, seals: 1),
            new(2, Product.Armor, "Quartermaster's coat", "Rare chest • Armor and maximum life with additional affixes.", 10,2,1,2,30, sealFaction: 2, seals: 1),
            new(2, Product.Tonic, "Rosehip infusion", "Brew 3 tonics • Each restores 40% of maximum life.", 0,1,0,2,10, sealFaction: 0, seals: 1),
            new(2, Product.Elixir, "Sage infusion", "Brew 3 elixirs • Each refills mana and ward.", 0,2,0,1,10, sealFaction: 4, seals: 1),
            new(2, Product.Manual, "Master's ledger", "Study once • Gain 1 attribute point and access tier III at Artifice II.", 0,7,3,2,60, sealFaction: 5, seals: 1),

            new(3, Product.Bag, "Distiller's Secret", "Legendary bag • At least 24 extra slots and flask recovery on critical hits.", 22,8,4,3,90,LegendaryPower.FlaskOnCrit, sealFaction: 0, seals: 2),
            new(3, Product.Magnet, "Pilgrim's Circuit", "Legendary magnet • Extra lightning chain and at least 2.5 m of reach.", 14,12,5,1,90,LegendaryPower.ExtraChain, sealFaction: 3, seals: 2),
            new(3, Product.Weapon, "Pallbearer's Due", "Legendary axe • Enemies explode on death.", 25,8,6,0,100,LegendaryPower.CorpseExplosionOnKill, sealFaction: 2, seals: 2),
            new(3, Product.Armor, "Briar Citadel", "Legendary chest • Reflect damage to attackers.", 20,5,5,4,95,LegendaryPower.Thorns, sealFaction: 1, seals: 2),
            new(3, Product.Tonic, "Rosehip concentrate", "Brew 6 tonics • Each restores 40% of maximum life.", 0,1,1,3,15, sealFaction: 0, seals: 2),
            new(3, Product.Elixir, "Sage concentrate", "Brew 6 elixirs • Each refills mana and ward.", 0,3,1,1,15, sealFaction: 5, seals: 2),
            new(3, Product.Manual, "Atlas of the six cities", "Study once • Gain 1 attribute point and 250 experience.", 0,12,5,4,150, sealFaction: 5, seals: 2),

            // Tier IV: one signature craft per city-state, each fed by that city's seals.
            new(4, Product.Signature, "Harvestwarden's Bandolier", "Legendary bag • Flask recovery on crits, plus a concentrated batch of 3 tonics and 3 elixirs.", 20,8,4,4,90, LegendaryPower.FlaskOnCrit, sealFaction: 0, seals: 3),
            new(4, Product.Signature, "Forgeheart Cuirass", "Legendary chest • Reflect damage with towering armor, life and fire resistance.", 28,6,5,2,110, LegendaryPower.Thorns, sealFaction: 1, seals: 3),
            new(4, Product.Signature, "Vanguard Aegis", "Legendary shield • Shock attackers on block with a very high block chance.", 24,6,5,2,110, LegendaryPower.ShockOnBlock, sealFaction: 2, seals: 3),
            new(4, Product.Signature, "Broker's Lodestone", "Legendary magnet • Large plunder and item rarity bonuses with long reach.", 16,12,6,1,120, LegendaryPower.ManaOnKill, sealFaction: 3, seals: 3),
            new(4, Product.Signature, "Arcanist's Sigil-Wand", "Legendary wand • Echo your casts with strong spell damage and cooldown recovery.", 14,14,6,2,110, LegendaryPower.EchoOnCast, sealFaction: 4, seals: 3),
            new(4, Product.Signature, "Votive of the Unbroken", "Legendary amulet • Gain ward on hit with strong ward and elemental resistances.", 12,12,6,4,110, LegendaryPower.WardOnHit, sealFaction: 5, seals: 3)
        };

        public const int Tiers = 4;
        public const int FieldTiers = 3;

        // Raised after every successful craft or study. Presentation listens for the workshop cue.
        public static event Action<CharacterState, DistrictRecipe> Crafted;

        static int Orb(CharacterState h)
        {
            for (int i = (int)CurrencyOrbId.Regal; i <= (int)CurrencyOrbId.Exalted; ++i)
                if (h.Currency[i] > 0) return i;
            return -1;
        }

        public static int OrbCount(CharacterState h)
        {
            long total = 0;
            for (int i = (int)CurrencyOrbId.Regal; i <= (int)CurrencyOrbId.Exalted; ++i)
                total += h.Currency[i];
            return (int)Math.Min(int.MaxValue, total);
        }

        public static int Yield(int tier) => tier * (tier + 1) / 2;
        public static int Unlocks(CharacterState h) =>
            1 + Math.Min(h.Manuals, Math.Min(2, DistrictProgress.Rank(h, PracticeKind.Artifice)));

        public static string Blocked(CharacterState h, DistrictRecipe r)
        {
            if (h.IsDead) return "Cannot craft while defeated";
            if (r.IsSignature)
            {
                if (Unlocks(h) < FieldTiers) return "Reach Artifice II and study the Master's ledger";
            }
            else if (r.Tier > h.Manuals + 1) return "Study the previous manual";
            else if (r.Tier > Unlocks(h)) return $"Finish {DistrictProgress.Goal(PracticeKind.Artifice, r.Tier-1)} crafts first";
            if (r.Product == Product.Manual && h.Manuals >= r.Tier) return "Already studied";
            if ((r.Product == Product.Tonic && h.Tonics + Yield(r.Tier) > 9) ||
                (r.Product == Product.Elixir && h.Elixirs + Yield(r.Tier) > 9)) return "Batch exceeds the limit of 9";
            if (r.IsSignature && r.SealFaction == 0 && (h.Tonics + 3 > 9 || h.Elixirs + 3 > 9)) return "Batch exceeds the limit of 9";
            if ((r.Product <= Product.Armor || r.IsSignature) && h.Inventory.Count >= h.BagCapacity()) return "Free a gear slot";
            if (r.OrbCost > 0 && Orb(h) < 0) return "Find a relic orb";
            if (r.Seals > 0 && DistrictProgress.Seals(h, r.SealFaction) < r.Seals)
                return $"Need {r.Seals} {FactionSealCatalog.Name(r.SealFaction)}";
            if (h.Scrap < r.Scrap || h.ArcaneDust < r.Dust || h.VeiledCrystals < r.Crystal ||
                h.Currency[(int)CurrencyOrbId.Essence] < r.Essence || h.Gold < r.Gold) return "Missing ingredients";
            return null;
        }

        public static bool Make(CharacterState h, int index, ItemGenerator generator)
        {
            if ((uint)index >= Recipes.Count) return false;
            var r = Recipes[index];
            if (Blocked(h, r) != null) return false;
            switch (r.Product)
            {
                case Product.Tonic: h.Tonics += Yield(r.Tier); break;
                case Product.Elixir: h.Elixirs += Yield(r.Tier); break;
                case Product.Manual:
                    h.Manuals++;
                    if (r.Tier == 3) ProgressionService.GainXP(h, 250);
                    break;
                case Product.Signature:
                    var signature = generator.FactionSignature(r.SealFaction, Math.Max(h.Level, 18));
                    if (!InventoryService.TryAdd(h, signature)) return false;
                    if (r.SealFaction == 0) { h.Tonics += 3; h.Elixirs += 3; }
                    break;
                default:
                    var slot = r.Product switch
                    {
                        Product.Bag => Slot.Bag, Product.Magnet => Slot.Magnet,
                        Product.Armor => Slot.Chest, _ => Slot.MainHand
                    };
                    // Utility gear needs a tier floor. Combat gear follows the player's level.
                    int level = slot is Slot.Bag or Slot.Magnet ? Math.Max(h.Level, (r.Tier - 1) * 8) : h.Level;
                    var item = r.Tier == 3 ? generator.Legendary(level, r.Power)
                        : generator.Generate(level, r.Tier == 1 ? Rarity.Magic : Rarity.Rare, slot);
                    if (!InventoryService.TryAdd(h, item)) return false;
                    break;
            }
            if (r.OrbCost > 0) h.Currency[Orb(h)]--;
            h.Scrap -= r.Scrap;
            h.ArcaneDust -= r.Dust;
            h.VeiledCrystals -= r.Crystal;
            h.Currency[(int)CurrencyOrbId.Essence] -= r.Essence;
            h.Gold -= r.Gold;
            if (r.Seals > 0) h.FactionSeals[r.SealFaction] -= r.Seals;
            DistrictProgress.Practice(h, PracticeKind.Artifice);
            Crafted?.Invoke(h, r);
            return true;
        }

        public static bool Drink(CharacterState h, Product kind, StatBlock stats)
        {
            if (h.IsDead || h.Life <= 0) return false;
            if (kind == Product.Tonic && h.Tonics > 0 && h.Life < stats.MaxLife)
            {
                h.Tonics--;
                h.Life = Mathf.Min(stats.MaxLife, h.Life + stats.MaxLife * .4f);
                return true;
            }
            if (kind == Product.Elixir && h.Elixirs > 0 && (h.Mana < stats.MaxMana || h.Ward < stats.MaxWard))
            {
                h.Elixirs--;
                h.Mana = stats.MaxMana;
                h.Ward = stats.MaxWard;
                return true;
            }
            return false;
        }
    }
}
