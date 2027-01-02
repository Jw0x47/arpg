using Ashenfall.Core;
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
        static string RecipeIcon(Product product) => product switch
        {
            Product.Bag => UiArt.Bag, Product.Magnet => UiArt.Magnet, Product.Weapon => UiArt.Axe,
            Product.Armor => UiArt.Shield, Product.Manual => UiArt.Star, _ => UiArt.Flask
        };

        void Workshop()
        {
            var hero=d.Hero;
            Header("Workshop");
            int unlocked=DistrictWorkshop.Unlocks(hero);
            int rank=DistrictProgress.Rank(hero,PracticeKind.Artifice);
            Section(59,103,462,"RECIPES    /    TIER");
            Section(551,103,669,"WORKBENCH");
            Label(845,103,375,26,$"Artifice {Grades[rank]}    •    {hero.Practice[3]} crafts",15,Teal,Right);
            const int rows=7;
            for (int i=1;i<=3;i++)
            {
                string name=i==1?"I   Field":i==2?"II   Guild":"III   Master";
                if (Button(59+156*(i-1),146,150,36,i>unlocked?name+"  ·  Locked":name,i==recipeTier))
                    recipeTier=i;
            }
            int start=(recipeTier-1)*rows;
            for (int i=0;i<rows;i++)
            {
                var row=DistrictWorkshop.Recipes[start+i];
                bool active=i==recipeRow;
                bool ready=DistrictWorkshop.Blocked(hero,row)==null;
                int y=193+i*69;
                Frame(59,y,462,61,active?Tint(Gold,.14f):Ink,active?Gold:Over(59,y,462,61)?Teal:Border);
                Icon(RecipeIcon(row.Product),74,y+13,35,active?Gold:Grey);
                Label(124,y+4,302,29,row.Name,18,active?Gold:White,Left,true);
                Label(124,y+31,275,23,Words(row.Product),14,Grey,Left);
                string status=ready?"Ready":recipeTier>unlocked?"Locked":
                    row.Product==Product.Manual&&hero.Manuals>=recipeTier?"Learned":"";
                Label(420,y+12,87,36,status,14,ready?Teal:Grey,Right,true);
                if (Click(59,y,462,61)) recipeRow=i;
            }

            var recipe=DistrictWorkshop.Recipes[start+recipeRow];
            string reason=DistrictWorkshop.Blocked(hero,recipe);
            Icon(RecipeIcon(recipe.Product),553,153,58,Gold);
            Label(630,142,577,36,recipe.Name,22,White,Left,true);
            Label(630,179,577,48,recipe.Detail,16,Grey,Left,false,true);
            Section(551,235,669,"INGREDIENTS");
            Label(926,235,280,24,"HELD   /   COST",14,Gold,Right,true);
            void Ingredient(int i,string name,string source,int held,int cost)
            {
                int y=272+i*30;
                Color tint=cost==0?Grey:held>=cost?Teal:Red;
                if (i%2==0) Fill(551,y,669,30,A(Ink,.52f));
                Label(562,y,160,30,name,16,cost>0?White:Grey,Left);
                Label(730,y,317,30,source,14,Grey,Left);
                Label(1050,y,155,30,$"{held:N0}   /   {cost}",16,tint,Right,cost>0);
            }
            Ingredient(0,"Scrap",$"Recycle junk or salvage gear in {Key(BindAction.Inventory)}",hero.Scrap,recipe.Scrap);
            Ingredient(1,"Arcane dust","Material caches and salvaged gear",hero.ArcaneDust,recipe.Dust);
            Ingredient(2,"Veiled crystals","Material caches and rare gear",hero.VeiledCrystals,recipe.Crystal);
            Ingredient(3,"Essence","Supplies and apothecaries",hero.Currency[(int)CurrencyOrbId.Essence],recipe.Essence);
            Ingredient(4,"Gold","Coin piles and treasuries",hero.Gold,recipe.Gold);
            Ingredient(5,"Relic orbs","Regal, then Chaos, then Exalted",DistrictWorkshop.OrbCount(hero),recipe.OrbCost);
            string verb=recipe.Product switch { Product.Manual=>"Study manual", Product.Tonic or Product.Elixir=>"Brew batch", _=>"Craft gear" };
            if (Button(551,466,669,44,reason??verb,reason==null,reason==null))
                actions?.MakeRecipe?.Invoke(start+recipeRow);

            Section(551,530,669,"REMEDIES    /    USE HERE OR IN THE FIELD");
            if (Button(551,575,328,42,$"{Key(BindAction.Tonic)}    Tonic     {hero.Tonics} / 9",false,hero.Tonics>0&&hero.Life<d.Stats.MaxLife))
                actions?.DrinkRemedy?.Invoke(true);
            if (Button(892,575,328,42,$"{Key(BindAction.Elixir)}    Elixir     {hero.Elixirs} / 9",false,hero.Elixirs>0&&(hero.Mana<d.Stats.MaxMana||hero.Ward<d.Stats.MaxWard)))
                actions?.DrinkRemedy?.Invoke(false);
            Label(551,623,328,35,"Restore 40% of maximum life",15,Grey);
            Label(892,623,328,35,"Refill mana and ward",15,Grey);
        }
    }
}
