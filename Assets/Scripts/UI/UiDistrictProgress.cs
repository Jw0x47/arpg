using System;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        static readonly (string name, string icon, string effect)[] Attributes =
        {
            ("Strength", UiArt.Axe, "+8 life   /   +2% melee damage"),
            ("Dexterity", UiArt.Arrow, "+10 evasion   /   +1% attack & cast speed   /   +0.5% crit"),
            ("Intelligence", UiArt.Staff, "+8 mana   /   +2% spell damage   /   +0.4% elemental res."),
            ("Constitution", UiArt.Shield, "+12 life   /   +6 armor"),
            ("Wisdom", UiArt.Crystal, "+6 ward   /   +0.5 mana per second"),
            ("Charisma", UiArt.Circle, "+5% plunder   /   +4% item rarity")
        };
        static readonly (string icon, string task, string bonus)[] Proficiencies =
        {
            (UiArt.Blade, "Land weapon hits on enemies", "+5% melee damage   /   +2% attack speed"),
            (UiArt.Staff, "Hit enemies with spells", "+5% spell damage   /   +2% cooldown recovery"),
            (UiArt.Bag, "Pick up items and supplies", "+0.35 m pickup radius"),
            (UiArt.Hammer, "Make recipes in the workshop", "+5% item rarity")
        };
        static readonly string[] Grades = {"Untrained","I","II","III","IV"};

        void CharacterSheet()
        {
            var hero = d.Hero;
            int available = DistrictProgress.Available(hero);
            Header("Character");
            Section(59,103,563,$"{hero.Name}    /    LEVEL {hero.Level}");
            string xp = hero.Level == GameLimits.MaxLevel ? "Max level" : $"{hero.Experience:N0} / {ProgressionService.RequiredXP(hero):N0} XP";
            Label(427,103,195,26,xp,15,Grey,Right);
            Section(650,103,570,"PROFICIENCIES    /    TRAIN THROUGH USE");
            Label(59,140,560,30,$"Attributes    •    {available} unspent",20,available>0?Teal:White,Left,true);
            Label(59,169,560,22,"Each level and each manual grants 1 point. Bonuses below are per point.",14,Grey,Left);
            for (int i=0; i<Attributes.Length; i++)
            {
                int y=201+i*78;
                var entry=Attributes[i];
                int spent=hero.Attributes[i];
                Frame(59,y,563,70,spent>0?Tint(Teal,.06f):Ink,spent>0?Tint(Teal,.35f):Border);
                Icon(entry.icon,75,y+16,37,spent>0?Teal:Grey);
                Label(130,y+6,270,29,entry.name,19,White,Left,true);
                Label(130,y+34,417,27,entry.effect,14,Grey,Left);
                Label(445,y+7,88,25,$"{spent} spent",15,spent>0?Teal:Grey,Right);
                if (Button(552,y+13,55,43,"+1",available>0,available>0)) actions?.ImproveAttribute?.Invoke(i);
            }
            for (int i=0; i<Proficiencies.Length; i++)
            {
                var skill=(PracticeKind)i;
                var entry=Proficiencies[i];
                var color=i switch { 0=>Ember,1=>Blue,2=>Teal,_=>Gold };
                int rank=DistrictProgress.Rank(hero,skill);
                int start=DistrictProgress.Goal(skill,rank);
                bool full=rank==DistrictProgress.MaxRank;
                int end=full?start:DistrictProgress.Goal(skill,rank+1);
                int amount=hero.Practice[i];
                int y=145+i*133;
                Frame(650,y,570,123,Tint(color,.06f),Tint(color,.38f));
                Icon(entry.icon,662,y+13,34,color);
                Label(706,y+6,231,32,skill.ToString(),20,White,Left,true);
                Label(950,y+6,252,32,rank==0?Grades[0]:"Rank "+Grades[rank],16,color,Right,true);
                Label(706,y+39,335,23,entry.task,15,Grey,Left);
                Label(1042,y+39,160,23,full?"Mastered":$"{amount} / {end}",15,White,Right);
                Fill(706,y+71,496,5,Tint(Grey,.24f));
                Fill(706,y+71,496*(full?1f:(float)(amount-start)/(end-start)),5,color);
                Label(706,y+84,496,26,entry.bonus+" per rank",15,color,Left);
            }
        }

        int recipeTier=1, recipeRow;
        static readonly string[] SealIcons = { UiArt.Flask, UiArt.Hammer, UiArt.Shield, UiArt.Magnet, UiArt.Staff, UiArt.Crystal };
        static string RecipeIcon(DistrictRecipe r) => r.IsSignature ? SealIcons[r.SealFaction] : r.Product switch
        {
            Product.Bag => UiArt.Bag, Product.Magnet => UiArt.Magnet, Product.Weapon => UiArt.Axe,
            Product.Armor => UiArt.Shield, Product.Manual => UiArt.Star, _ => UiArt.Flask
        };

        static int RecipesInTier(int tier) => tier>DistrictWorkshop.FieldTiers?6:7;
        static int FirstRecipe(int tier) => Math.Min(tier-1,DistrictWorkshop.FieldTiers)*7;

        void Workshop()
        {
            var hero=d.Hero;
            Header("Workshop");
            int unlocked=DistrictWorkshop.Unlocks(hero);
            int rank=DistrictProgress.Rank(hero,PracticeKind.Artifice);
            Section(59,103,462,"RECIPES    /    TIER");
            Section(551,103,669,"WORKBENCH");
            Label(845,103,375,26,$"Artifice {Grades[rank]}    •    {hero.Practice[3]} crafts",15,Teal,Right);
            string[] tabs={"I   Field","II   Guild","III   Master","IV   Faction"};
            for (int i=1;i<=DistrictWorkshop.Tiers;i++)
                if (Button(59+118*(i-1),146,108,34,tabs[i-1],i==recipeTier))
                    recipeTier=i;
            bool lockedTier=recipeTier>DistrictWorkshop.FieldTiers?unlocked<DistrictWorkshop.FieldTiers:recipeTier>unlocked;
            int rows=RecipesInTier(recipeTier);
            recipeRow=Mathf.Clamp(recipeRow,0,rows-1);
            int start=FirstRecipe(recipeTier);
            var selected=DistrictWorkshop.Recipes[start+recipeRow];
            for (int i=0;i<rows;i++)
            {
                var row=DistrictWorkshop.Recipes[start+i];
                bool active=i==recipeRow;
                bool ready=DistrictWorkshop.Blocked(hero,row)==null;
                int y=187+i*62;
                Frame(59,y,462,56,active?Tint(Gold,.14f):Ink,active?Gold:Over(59,y,462,56)?Teal:Border);
                Icon(RecipeIcon(row),74,y+10,35,active?Gold:Grey);
                Label(124,y+2,302,29,row.Name,18,active?Gold:White,Left,true);
                string sub=row.IsSignature?FactionSealCatalog.Provenance(row.SealFaction):
                    Words(row.Product)+(row.Seals>0?$"    •    {row.Seals} {FactionSealCatalog.Factions[row.SealFaction]}":"");
                Label(124,y+29,290,22,sub,14,Grey,Left);
                bool seals=row.Seals>0&&DistrictProgress.Seals(hero,row.SealFaction)<row.Seals;
                string status=ready?"Ready":lockedTier?"Locked":
                    row.Product==Product.Manual&&hero.Manuals>=recipeTier?"Learned":seals?"Need seals":"";
                Label(420,y+10,92,36,status,14,ready?Teal:seals?Gold:Grey,Right,true);
                if (Click(59,y,462,56)) recipeRow=i;
            }

            // Held seals, one badge per city-state. The selected recipe's seal is outlined.
            for (int i=0;i<FactionSealCatalog.Count;i++)
            {
                float x=59+i*77;
                var tint=FactionSealCatalog.Tint(i);
                bool need=selected.Seals>0&&selected.SealFaction==i;
                int held=DistrictProgress.Seals(hero,i);
                Frame(x,626,73,46,Tint(tint,held>0?.16f:.05f),need?Gold:Tint(tint,held>0?.55f:.22f));
                Diamond(x+13,626+14,6,held>0?tint:Tint(Grey,.6f));
                Label(x+22,626+2,47,24,held.ToString("N0"),18,held>0?White:Grey,Right,true);
                Label(x+3,626+26,67,18,FactionSealCatalog.Factions[i],12,need?Gold:Grey);
            }

            var recipe=selected;
            string reason=DistrictWorkshop.Blocked(hero,recipe);
            Icon(RecipeIcon(recipe),553,153,58,Gold);
            Label(630,142,577,36,recipe.Name,22,White,Left,true);
            Label(630,179,577,48,recipe.Detail,16,Grey,Left,false,true);
            Section(551,235,669,"INGREDIENTS");
            Label(926,235,280,24,"HELD   /   COST",14,Gold,Right,true);
            void Ingredient(int i,string name,string source,int held,int cost)
            {
                int y=270+i*28;
                Color tint=cost==0?Grey:held>=cost?Teal:Red;
                if (i%2==0) Fill(551,y,669,28,A(Ink,.52f));
                Label(562,y,160,28,name,16,cost>0?White:Grey,Left);
                Label(730,y,317,28,source,14,Grey,Left);
                Label(1050,y,155,28,$"{held:N0}   /   {cost}",16,tint,Right,cost>0);
            }
            Ingredient(0,"Scrap",$"Recycle junk or salvage gear in {Key(BindAction.Inventory)}",hero.Scrap,recipe.Scrap);
            Ingredient(1,"Arcane dust","Material caches and salvaged gear",hero.ArcaneDust,recipe.Dust);
            Ingredient(2,"Veiled crystals","Material caches and rare gear",hero.VeiledCrystals,recipe.Crystal);
            Ingredient(3,"Essence","Supplies and apothecaries",hero.Currency[(int)CurrencyOrbId.Essence],recipe.Essence);
            Ingredient(4,"Gold","Coin piles and treasuries",hero.Gold,recipe.Gold);
            Ingredient(5,"Relic orbs","Regal, then Chaos, then Exalted",DistrictWorkshop.OrbCount(hero),recipe.OrbCost);
            if (recipe.Seals>0)
                Ingredient(6,FactionSealCatalog.Name(recipe.SealFaction),FactionSealCatalog.Provenance(recipe.SealFaction),
                    DistrictProgress.Seals(hero,recipe.SealFaction),recipe.Seals);
            else Ingredient(6,"Faction seal","Tiers II - IV use seals from extracted runs",0,0);
            string verb=recipe.Product switch { Product.Manual=>"Study manual", Product.Tonic or Product.Elixir=>"Brew batch",
                Product.Signature=>"Craft signature", _=>"Craft gear" };
            if (Button(551,474,669,40,reason??verb,reason==null,reason==null))
                actions?.MakeRecipe?.Invoke(start+recipeRow);

            Section(551,526,669,"REMEDIES    /    USE HERE OR IN THE FIELD");
            if (Button(551,564,328,38,$"{Key(BindAction.Tonic)}    Tonic     {hero.Tonics} / 9",false,hero.Tonics>0&&hero.Life<d.Stats.MaxLife))
                actions?.DrinkRemedy?.Invoke(true);
            if (Button(892,564,328,38,$"{Key(BindAction.Elixir)}    Elixir     {hero.Elixirs} / 9",false,hero.Elixirs>0&&(hero.Mana<d.Stats.MaxMana||hero.Ward<d.Stats.MaxWard)))
                actions?.DrinkRemedy?.Invoke(false);
            Label(551,606,328,24,"Restore 40% of maximum life",15,Grey);
            Label(892,606,328,24,"Refill mana and ward",15,Grey);
        }
    }
}
