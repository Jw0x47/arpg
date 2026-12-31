using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        static readonly string[] Relics={
            "6 4 26 4 24 14 16 20 8 14 6 4/16 20 16 28/9 28 23 28",
            "4 6 16 2 28 6 24 23 16 30 8 23 4 6/8 10 14 14 10 16/24 10 18 14 22 16/13 22 19 22",
            "16 29 16 13/16 23 7 21 3 12 13 14 16 23/16 21 19 10 29 6 26 17 16 21/16 14 11 8 16 2 21 8 16 14",
            "3 12 11 3 22 5 29 16 22 27 10 29 3 21 3 12/9 13 16 7 23 15 16 25 9 13/16 7 16 25/9 13 23 15"
        };
        static readonly Color[] RelicColors={Red,Gold,Teal,Blue};
        static readonly string[] RelicNames={"Goblet","Idol","Spore","Runic Geode"};
        static string Lines(int n) => n==1?"1 line":$"{n} lines";
        static string Clock(float seconds)
        {
            int t=Mathf.Max(0,Mathf.CeilToInt(seconds));
            return $"{t/60:00}:{t%60:00}";
        }

        PlunderFeedEntry latestPickup;
        float pickupTime;

        void PlunderFeed()
        {
            var feed=d.Vault.PlunderFeed;
            if(feed.Count==0) { latestPickup=null; return; }
            // Only a new row scrolls the stack. Coalescing an amount refreshes the fade.
            if(latestPickup!=feed[feed.Count-1])
            {
                pickupTime=latestPickup==null?Time.time-.14f:Time.time;
                latestPickup=feed[feed.Count-1];
            }
            float slide=Mathf.SmoothStep(25,0,(Time.time-pickupTime)/.14f);
            BeginGroup(new Rect(21,410,248,150));
            try { DrawPickups(feed,slide); }
            finally { EndGroup(); }
        }

        void DrawPickups(List<PlunderFeedEntry> feed,float slide)
        {
            int row=0;
            for(int i=feed.Count-1;i>=0 && row<6;i--)
            {
                var entry=feed[i];
                if(entry.RemainingSeconds<=0) continue;
                float fade=Mathf.Clamp01(entry.RemainingSeconds/.45f);
                float y=127+slide-25*row++;
                var color=A(entry.Color,fade);
                string icon=entry.Label switch
                {
                    "Gold"=>UiArt.Circle, "XP" or "Plunder XP"=>UiArt.Star,
                    "Potion" or "Potion charge"=>UiArt.Flask, "Scrap"=>UiArt.Hammer,
                    "Essence"=>UiArt.Flame, _=>UiArt.Crystal
                };
                Fill(0,y,248,23,A(Ink,.82f*fade));
                Fill(0,y,3,23,color);
                Icon(icon,8,y+2,19,color);
                Label(34,y,144,23,entry.Label,15,color,Left,true);
                if(entry.Amount>0) Label(180,y,59,23,$"+{entry.Amount}",15,A(White,fade),Right,true);
            }
        }

        void VaultHud()
        {
            var v=d.Vault;
            var layout=d.Layout;
            bool relaxed=d.Options.RelaxedVaultTimer;
            bool rush=layout.Objective==VaultObjectiveKind.ElixirRush;
            bool hunt=layout.Objective==VaultObjectiveKind.ScavengerHunt;
            int goal=Mathf.Max(1,rush?layout.ElixirGoal:v.ObjectiveGoal);
            float progress=Mathf.Clamp01((float)v.ObjectiveProgress/goal);
            Color clock=relaxed?Teal:v.RemainingSeconds<=90?Red:Gold;
            int bottom=hunt?173:rush?135:113;
            Fill(21,23,306,bottom-23,A(Ink,.87f));
            Fill(21,23,3,bottom-23,clock);
            Label(36,27,194,29,d.AreaName??"Vault",17,Gold,Left,true);
            Label(232,26,82,30,relaxed?"Relaxed":Clock(v.RemainingSeconds),20,clock,Right,true);
            Label(36,57,198,26,Words(layout.Objective),17,White,Left,true);
            string count=v.ObjectiveComplete?"Complete":rush?$"{progress:P0}":hunt?"":$"{v.ObjectiveProgress} / {goal}";
            Label(226,57,88,26,count,16,Teal,Right,true);
            string hint=v.ObjectiveComplete?"Extract at the Entry Portal" : layout.Objective switch
            {
                VaultObjectiveKind.Monoliths=>"Ignite the monoliths",
                VaultObjectiveKind.Braziers=>"Stay within 9 m for 8s or clear guards",
                VaultObjectiveKind.GuardianHunt=>"Slay the Guardian for three hoard chests",
                VaultObjectiveKind.ElixirRush=>progress>=1?"Touch the Purple Lodestone":"Jackpot   /   "+Words(layout.ElixirJackpot),
                _=>"Turn in relics at the Scavenger Altar"
            };
            Label(36,82,278,26,hint,15,Grey,Left);
            if(rush)
            {
                Fill(36,113,278,10,Tint(Elements[4]));
                Fill(36,113,278*progress,10,Elements[4]);
            }
            if(hunt)
            {
                for(int i=0;i<GameLimits.ScavengerItems;i++)
                {
                    int x=35+i%2*142,y=110+i/2*29;
                    int need=layout.ScavengerNeeds[i],have=v.ScavengerCounts[i];
                    Icon(Relics[i],x,y,23,need>0?RelicColors[i]:Grey);
                    string name=RelicNames[i];
                    Label(x+27,y,108,23,$"{name}   {have}/{need}",14,have>=need?Teal:White,Left);
                }
            }
            Fill(21,bottom+3,306,55,A(Ink,.8f));
            Label(35,bottom+5,278,24,$"B    Bingo     /     {Lines(v.Bingo?.CompletedLines??0)}",15,Gold,Left,true);
            string pulse=v.HunterSeconds>0?$"   {Mathf.CeilToInt(v.HunterSeconds)}s":"";
            Label(35,bottom+29,278,25,$"H    Hunter   {d.Hero.HunterFilter}{pulse}      Shift+H   Filter",14,Teal,Left);
            Label(24,bottom+60,300,25,d.Status,15,Teal,Left);
        }

        static Color BeaconColor(HunterBeaconData beacon) => beacon.Kind switch
        {
            VaultInteractionKind.Spawner=>Red, VaultInteractionKind.DungeonDoor=>Gold,
            VaultInteractionKind.Chest=>beacon.ChestKind switch
            {
                VaultChestKind.Ornate=>Ember,VaultChestKind.Gilded=>Gold,VaultChestKind.Living=>Teal,
                VaultChestKind.Altar=>Elements[4],_=>White
            },
            VaultInteractionKind.Poi=>Grey,_=>Blue
        };

        readonly List<(HunterBeaconData beacon,Vector2 point,float distance)> visibleBeacons=new();
        void HunterBeacons()
        {
            visibleBeacons.Clear();
            Vector3 eye=d.Camera.transform.position;
            foreach(var b in d.Vault.Beacons)
                if(Project(b.Position,out var point))
                    visibleBeacons.Add((b,point,Vector3.Distance(eye,b.Position)));
            visibleBeacons.Sort((a,b)=>a.distance.CompareTo(b.distance));
            int count=0;
            foreach(var (b,p,distance) in visibleBeacons)
            {
                Rect rect=new(Mathf.Clamp(p.x-82,6,1110),p.y-14,164,28);
                for(int i=0;i<=6;i++)
                {
                    rect.y=p.y-14+((i+1)/2)*32*(i%2==0?1:-1);
                    if(rect.y<10 || rect.yMax>580) continue;
                    bool blocked=false;
                    foreach(var other in plates)
                        if(rect.Overlaps(other)) { blocked=true; break; }
                    if(blocked) continue;
                    plates.Add(rect);
                    Color c=BeaconColor(b);
                    if(!rect.Contains(p)) Line(p.x,p.y,rect.center.x,rect.center.y,A(c,.65f));
                    Frame(rect.x,rect.y,rect.width,rect.height,Ink,c);
                    float delta=b.Position.y-eye.y;
                    if(Mathf.Abs(delta)<=2.5f) Dot(rect.x+13,rect.center.y,7,c);
                    else Image(delta>0?art.Above:art.Below,rect.x+7,rect.center.y-6,12,12,c);
                    string label=string.IsNullOrEmpty(b.Label)?
                        b.Kind==VaultInteractionKind.Chest?b.ChestKind.ToString():Words(b.Kind):b.Label;
                    Label(rect.x+24,rect.y,89,28,label,14,c,Left,true);
                    Label(rect.x+114,rect.y,43,28,$"{distance:0}m",14,White,Right);
                    count++;
                    break;
                }
                if(count>=12) break;
            }
        }

        void Bingo()
        {
            var card=d.Vault.Bingo;
            Card(205,56,870,608);
            Label(237,73,455,46,"Vault Bingo",27,White,Left,true);
            Label(648,73,246,46,$"{Lines(card?.CompletedLines??0)} completed",18,Teal,Right);
            if(Button(917,79,126,34,"B   Close")) Request(PanelId.None);
            if(card==null) return;
            for(int i=0;i<9;i++)
            {
                var tile=card.Tiles[i];
                float x=237+i%3*272,y=138+i/3*151;
                bool done=tile.Complete;
                Color c=done?Teal:Gold;
                Frame(x,y,262,141,done?Tint(Teal):Ink,done?Teal:Border);
                Icon(done?UiArt.Star:UiArt.Crystal,x+116,y+11,30,c);
                Label(x+10,y+44,242,43,tile.Label??Words(tile.Kind),17,White,Center,true,true);
                Label(x+10,y+91,242,26,done?"Complete":$"{tile.Progress} / {tile.Target}",16,c);
                Fill(x+21,y+122,220,4,Tint(Grey));
                Fill(x+21,y+122,220*Mathf.Clamp01((float)tile.Progress/Mathf.Max(1,tile.Target)),4,c);
            }
            Label(237,600,806,37,"Complete the objective and extract.   0 lines   Standard   /   1   Gilded   /   2+   Omega",17,Gold);
        }

        void Bounties()
        {
            var list=d.Hero.Bounties;
            Card(128,90,1024,552);
            Label(164,142,630,46,"Emberhold   /   Bounty Table",26,White,Left,true);
            Label(770,142,182,46,$"{d.Hero.Gold} gold",18,Gold,Right);
            if(Button(976,149,140,35,"Esc   Close")) Request(PanelId.None);
            if (Button(163,572,954,49,$"Enter Vault    /    Level {d.Hero.Level}    /    Free",true))
            { actions.OpenVault?.Invoke(); return; }
            for(int i=0;i<Mathf.Min(list.Count,GameLimits.BountySlots);i++)
            {
                int y=207+i*120;
                var b=list[i];
                Frame(163,y,954,108,Ink,b.Claimable?Teal:Border);
                Seal(218,y+54,29,UiArt.Crystal,b.Claimable?Teal:Gold);
                Label(274,y+15,350,36,b.Label??Words(b.Kind),20,White,Left,true);
                Label(274,y+52,350,36,$"{b.RewardGold} gold     /     {b.RewardExperience} XP",17,Gold,Left);
                Label(637,y+17,144,39,$"{b.Progress} / {b.Target}",19,Teal);
                Fill(637,y+65,144,6,Tint(Teal));
                Fill(637,y+65,144*Mathf.Clamp01((float)b.Progress/Mathf.Max(1,b.Target)),6,Teal);
                if(Button(806,y+31,137,46,b.Claimed?"Claimed":"Claim",b.Claimable,b.Claimable))
                { actions.Vault.ClaimBounty?.Invoke(i); return; }
                if(Button(955,y+31,137,46,"Reroll",false,!b.Claimable))
                { actions.Vault.RerollBounty?.Invoke(i); return; }
            }
        }

        void VaultSummary()
        {
            var s=d.Vault.Summary;
            if(s==null) return;
            Card(279,64,722,592);
            Label(314,86,652,47,s.TimedOut?"Time expired":s.Extracted?"Vault extracted":"Vault ended",30,White,Center,true);
            Label(314,135,652,28,$"{Words(s.Objective)}   /   {(s.ObjectiveComplete?"Complete":"Incomplete")}     •     {Clock(s.ElapsedSeconds)} elapsed",18,Teal);
            Section(327,189,626,$"RUN SUMMARY      /      SEED   {s.Seed}");
            void Stat(int x,int y,string name,int n)
            {
                Label(x,y,202,35,name,17,Grey,Left);
                Label(x+202,y,82,35,n.ToString(),18,White,Right,true);
            }
            Stat(327,233,"Plunder XP",s.Experience); Stat(669,233,"Extraction bonus XP",s.ExtractionBonusXp);
            Stat(327,272,"Chests opened",s.ChestsOpened); Stat(669,272,"Cages shattered",s.SpawnersShattered);
            Stat(327,311,"Gold",s.Gold); Stat(669,311,"Bingo lines",s.BingoLines);
            Fill(327,362,626,1,Border);
            bool claim=s.CrateEarned && !s.CrateClaimed;
            Seal(640,430,46,UiArt.Star,s.CrateEarned?Gold:Grey);
            Label(327,491,626,36,s.CrateEarned?$"{s.CrateTier} Vault Crate"+(s.CrateClaimed?"   /   Claimed":""):"No crate earned",23,Gold,Center,true);
            Label(327,530,626,27,s.Extracted?"Extraction secured   •   +50% plunder XP":"Extraction bonus forfeited",16,s.Extracted?Teal:Red);
            if(Button(399,577,482,49,claim?"Claim crate":"Continue",true))
                (claim?actions.Vault.ClaimCrate:actions.Vault.ContinueSummary)?.Invoke();
        }
    }
}
