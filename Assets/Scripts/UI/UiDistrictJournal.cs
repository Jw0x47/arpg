using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        static readonly string[] ContractIcons = { UiArt.Flame, UiArt.Bag, UiArt.Star, UiArt.Shield };
        void DistrictJournal()
        {
            var j = d.Journal;
            if (j == null) return;
            Card(68,42,1144,636);
            Label(104,66,580,40,"Expedition journal",31,White,Left,true);
            Label(104,111,750,25,d.Away ? "Contract locked until you return" : "Choose one contract before leaving Market Square.",17,Grey,Left);
            if (Button(1010,73,158,40,$"{Key(BindAction.Journal)}   Close")) { Request(PanelId.None); return; }
            for (int i=0; i<4; ++i)
            {
                int x=104+270*i;
                bool active=i==j.Choice;
                if (Button(x,156,256,53,j.Titles[i],active,!d.Away || active)) j.Select?.Invoke(i);
                if (active) Fill(x,209,256,3,Teal);
            }
            Icon(ContractIcons[j.Choice],107,248,42,Gold);
            Label(164,246,400,46,j.Status,23,j.Ready?Teal:White,Left,true);
            Label(106,303,484,93,j.Descriptions[j.Choice],18,White,Left,false,true);
            if (j.Choice==1)
            {
                Stamp(110,"Essence",j.Supplies);
                Stamp(280,"Arcane dust",j.Dust);
                Stamp(470,"Gold",j.Gold);
            }
            else Label(106,413,495,25,$"{j.Areas} areas explored     •     {d.RunKills} foes     •     {d.RunFinds} finds",16,Grey,Left);
            Label(106,462,500,34,j.Ready?"Contract complete":"Completion reward",19,Gold,Left,true);
            Label(106,498,480,48,"Rare equipment, 100 gold and bonus experience on safe return.",17,White,Left,false,true);
            Label(633,238,535,36,"NINE MARKS     /     "+j.Lines+" LINES",16,j.Choice==2?Gold:Grey,Left,true);
            for (int i=0; i<9; i++)
            {
                int x=632+i%3*180, y=283+i/3*87;
                bool hit=j.Marked[i];
                Frame(x,y,170,77,hit?Hex(0x174443):Ink,hit?Teal:Border);
                Diamond(x+85,y+19,6,hit?Teal:Border);
                Label(x+4,y+26,162,39,j.Marks[i],17,hit?Teal:White);
            }
            Fill(104,569,1060,1,Border);
            Label(106,582,1058,29,$"You can leave early. Use {Key(BindAction.Interact)} at the Safe Haven arch or a wild waystone arch to secure your haul.",18,Teal,Left,true);
            Label(106,616,1058,28,"Death, timeout or quitting while away forfeits changes since departure. Menus pause the clock.",16,Grey,Left);
            void Stamp(int x,string label,bool earned)
            {
                Diamond(x,425,7,earned?Teal:Border);
                Label(x+14,408,144,34,label,17,earned?Teal:Grey,Left);
            }
        }

        void DistrictSummary()
        {
            var j = d.Journal;
            if (j==null) return;
            Card(196,64,888,592);
            Icon(j.Ready ? UiArt.Star : UiArt.Bag,602,94,76,Gold);
            Label(210,176,860,52,j.Ready?"Contract fulfilled":"Returned safely",36,White,Center,true);
            int elapsed=Mathf.FloorToInt(1200-d.DistrictSeconds);
            Label(220,233,840,31,$"{d.Contract}    /    {elapsed/60:00}:{elapsed%60:00}    /    Seed {d.Layout.Seed}",18,Grey);
            Fill(245,287,790,1,Border);
            StatColumn(245,d.RunFinds,"FINDS");
            StatColumn(445,j.Gear,"GEAR");
            StatColumn(645,j.Areas,"AREAS");
            StatColumn(845,d.RunKills,"FOES");
            Fill(245,392,790,1,Border);
            Label(233,415,814,32,j.Ready?j.Prize:"Your collected items are safe.",21,Teal,Center,true);
            Label(233,461,814,29,$"+{j.Xp} experience    •    +{j.Bonus} gold    •    {j.Treasuries} treasuries opened",17,White);
            Label(231,506,818,29,"Progress saved. Your next expedition starts with a fresh map.",16,Grey);
            if (Button(395,559,490,54,"Return to Market Square",true)) j.Continue?.Invoke();
            void StatColumn(int x,int n,string text)
            {
                Label(x,300,190,45,n.ToString(),29,White,Center,true);
                Label(x,344,190,32,text,14,Gold);
            }
        }
    }
}
