using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Items;
using UnityEngine;

namespace Ashenfall.Progression
{
    public enum Product { Bag, Magnet, Weapon, Armor, Tonic, Elixir, Manual }

    public sealed class DistrictRecipe
    {
        public readonly Product Product;
        public readonly int Tier, Scrap, Dust, Crystal, Essence, Gold;
        public readonly string Name, Detail;
        public readonly LegendaryPower Power;
        public int OrbCost => Tier == 3 && Product <= Product.Armor ? 1 : 0;

        public DistrictRecipe(int tier, Product product, string name, string detail,
            int scrap, int dust, int crystal, int essence, int gold, LegendaryPower power = default)
        {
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

            new(2, Product.Bag, "Merchant's pack", "Rare bag • At least 16 extra slots for gear and 16 for junk.", 12,4,1,0,35),
            new(2, Product.Magnet, "Surveyor's needle", "Rare magnet • At least 2.1 m of extra pickup range.", 8,5,2,0,35),
            new(2, Product.Weapon, "Guild weapon", "Rare main hand • Random weapon with additional affixes.", 14,3,2,0,40),
            new(2, Product.Armor, "Quartermaster's coat", "Rare chest • Armor and maximum life with additional affixes.", 10,2,1,2,30),
            new(2, Product.Tonic, "Rosehip infusion", "Brew 3 tonics • Each restores 40% of maximum life.", 0,1,0,2,10),
            new(2, Product.Elixir, "Sage infusion", "Brew 3 elixirs • Each refills mana and ward.", 0,2,0,1,10),
            new(2, Product.Manual, "Master's ledger", "Study once • Gain 1 attribute point and access tier III at Artifice II.", 0,7,3,2,60),

            new(3, Product.Bag, "Distiller's Secret", "Legendary bag • At least 24 extra slots and flask recovery on critical hits.", 22,8,4,3,90,LegendaryPower.FlaskOnCrit),
            new(3, Product.Magnet, "Pilgrim's Circuit", "Legendary magnet • Extra lightning chain and at least 2.5 m of reach.", 14,12,5,1,90,LegendaryPower.ExtraChain),
            new(3, Product.Weapon, "Pallbearer's Due", "Legendary axe • Enemies explode on death.", 25,8,6,0,100,LegendaryPower.CorpseExplosionOnKill),
            new(3, Product.Armor, "Briar Citadel", "Legendary chest • Reflect damage to attackers.", 20,5,5,4,95,LegendaryPower.Thorns),
            new(3, Product.Tonic, "Rosehip concentrate", "Brew 6 tonics • Each restores 40% of maximum life.", 0,1,1,3,15),
            new(3, Product.Elixir, "Sage concentrate", "Brew 6 elixirs • Each refills mana and ward.", 0,3,1,1,15),
            new(3, Product.Manual, "Atlas of the six cities", "Study once • Gain 1 attribute point and 250 experience.", 0,12,5,4,150)
        };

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
            if (r.Tier > h.Manuals + 1) return "Study the previous manual";
            if (r.Tier > Unlocks(h)) return $"Finish {DistrictProgress.Goal(PracticeKind.Artifice, r.Tier-1)} crafts first";
            if (r.Product == Product.Manual && h.Manuals >= r.Tier) return "Already studied";
            if ((r.Product == Product.Tonic && h.Tonics + Yield(r.Tier) > 9) ||
                (r.Product == Product.Elixir && h.Elixirs + Yield(r.Tier) > 9)) return "Batch exceeds the limit of 9";
            if (r.Product <= Product.Armor && h.Inventory.Count >= h.BagCapacity()) return "Free a gear slot";
            if (r.OrbCost > 0 && Orb(h) < 0) return "Find a relic orb";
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
            DistrictProgress.Practice(h, PracticeKind.Artifice);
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
