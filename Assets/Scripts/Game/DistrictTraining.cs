using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Progression;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        void TrainDistrictHit(HitEvent e)
        {
            const HitFlags secondary = HitFlags.LegendaryProc | HitFlags.Reflected | HitFlags.DamageOverTime;
            if (!InHarvest || !Playing || e.Hit.Faction != Faction.Player || e.Target is not MonsterActor ||
                e.Result.DamageDealt <= 0 || (e.Hit.Flags & secondary) != 0) return;
            Practice((e.Hit.Flags & HitFlags.Spell) != 0 ? PracticeKind.Spellcraft : PracticeKind.Arms);
        }

        void TrainDistrictKill(MonsterKilledEvent e)
        {
            if (!InHarvest || !Playing || e.Monster == null || !Combat.IsAlive) return;
            int amount = e.Monster.Rank == MonsterRank.Normal ? 12 : 30;
            if (ProgressionService.GainXP(Hero, amount) > 0)
            {
                RefreshStats();
                UI.Notify($"Level {Hero.Level}  •  P to improve an attribute");
            }
            Feed("XP", amount, Color.green);
        }

        void TrainScavenging() => Practice(PracticeKind.Scavenging);

        void Practice(PracticeKind skill)
        {
            if (!InHarvest || !Playing || !DistrictProgress.Practice(Hero, skill)) return;
            RefreshStats();
            UI.Notify($"{skill} rank {DistrictProgress.Rank(Hero, skill)}  •  P to view bonuses");
        }

        void ImproveAttribute(int index)
        {
            if (!InHarvest || !At(PanelId.Passives) || !DistrictProgress.Invest(Hero, index)) return;
            RefreshStats();
        }

        void MakeRecipe(int index)
        {
            if (!InHarvest || !At(PanelId.Crafting) || (uint)index >= DistrictWorkshop.Recipes.Count) return;
            var recipe = DistrictWorkshop.Recipes[index];
            int rank = DistrictProgress.Rank(Hero, PracticeKind.Artifice);
            if (!DistrictWorkshop.Make(Hero, index, items))
            {
                UI.Notify(DistrictWorkshop.Blocked(Hero, recipe) ?? "Cannot craft this recipe.");
                return;
            }
            RefreshStats();
            int promoted = DistrictProgress.Rank(Hero, PracticeKind.Artifice);
            string result = recipe.Product switch
            {
                Product.Manual => "Studied  •  P to spend an attribute point",
                Product.Tonic or Product.Elixir => $"Brewed {DistrictWorkshop.Yield(recipe.Tier)}  •  {recipe.Name}",
                _ => $"Crafted  •  {Hero.Inventory[Hero.Inventory.Count - 1].Name}"
            };
            UI.Notify(promoted > rank ? $"{result}  •  Artifice {promoted}" : result);
        }

        void DrinkRemedy(bool tonic)
        {
            if (!InHarvest || (!Playing && !At(PanelId.Inventory) && !At(PanelId.Crafting)) || !Combat.IsAlive) return;
            bool used = DistrictWorkshop.Drink(Hero, tonic ? Product.Tonic : Product.Elixir, Combat.Stats);
            string name = tonic ? "Tonic" : "Elixir";
            int count = tonic ? Hero.Tonics : Hero.Elixirs;
            UI.Notify(used ? $"{name} used  •  {count} left" : count == 0 ? $"No {name}  •  J to brew" : "Already full");
        }
    }
}
