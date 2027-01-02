using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        static string BuildId => BuildStamp.DisplayId;
        const string ArchGlyph="3 29 3 14 5 9 10 5 16 3 22 5 27 9 29 14 29 29 23 29 23 15 21 11 16 9 11 11 9 15 9 29 3 29/1 18 10 18/22 18 31 18/12 24 16 20 20 24/16 20 16 30";

        bool Primary(float x,float y,float w,float h,string text)
        {
            bool over=Over(x,y,w,h);
            Fill(x,y,w,h,over?White:Gold);
            Fill(x+3,y+3,w-6,1,A(Ink,.28f));
            Fill(x+3,y+h-4,w-6,1,A(Ink,.28f));
            Diamond(x+21,y+h*.5f,4,Ink);
            Diamond(x+w-21,y+h*.5f,4,Ink);
            Label(x+32,y,w-64,h,text,19,Ink,Center,true);
            return Click(x,y,w,h);
        }

        void ExpeditionTitle()
        {
            if (!vista && Painting) vista=PaintVista();
            Fill(-2000,-2000,5280,4720,Ink);
            if(vista)Image(vista,0,0,1280,720,Color.white);
            int x=59,w=383;
            Icon(UiArt.Flame,x,40,53,Gold);
            Label(x+64,36,w-64,62,"ASHENFALL",49,White,Left,true);
            Fill(x+4,112,77,1,Border);
            Fill(x+w-81,112,77,1,Border);
            Label(x+81,96,w-162,32,"T H E    R E C L A I M E D    W I L D S",14,Gold,Center,true);
            Label(x,156,w,24,"CHOOSE  A  CHARACTER",14,Grey,Left,true);
            for(int i=0;i<3;i++)
            {
                int y=188+i*58;
                var h=d.Saves[i]?.Character;
                bool chosen=i==save, invalid=d.SaveErrors[i]!=null;
                Color edge=chosen?Gold:Over(x,y,w,51)?Teal:Tint(Grey,.42f);
                Frame(x,y,w,51,chosen?Tint(Gold,.19f):PanelColor,edge);
                if(chosen)Fill(x,y,4,51,Gold);
                Label(x+6,y,46,51,$"0{i+1}",16,chosen?Gold:Grey);
                Label(x+55,y,184,51,invalid?"Unreadable save":h?.Name??"New character",18,White,Left,true);
                string tag=invalid?"Check slot":h==null?"Empty":h.Hardcore&&h.IsDead?"Fallen":
                    (h.Hardcore?"Hardcore   ":"")+$"Lv {h.Level}";
                Label(x+238,y,w-254,51,tag,15,invalid||h?.Hardcore==true?Ember:Grey,Right);
                if(Click(x,y,w,51))
                {
                    SelectSlot(i);
                    hardcore=false;
                }
            }
            var file=d.Saves[save];
            var hero=file?.Character;
            if(d.SaveErrors[save]!=null)
            {
                Label(x,386,w,101,"This slot could not be loaded. Try another slot or back up your save before deleting it.",17,White,Left,false,true);
                DeleteSlot();
            }
            else if(hero==null)
            {
                Label(x,378,209,24,"Character name",16,White,Left);
                Label(x+221,378,162,24,"Seed  •  optional",16,Grey,Left);
                Frame(x,408,208,44,PanelColor,Tint(Grey,.46f));
                Frame(x+220,408,163,44,PanelColor,Tint(Grey,.46f));
                nameStyle??=TextInputStyle(Left);
                seedStyle??=TextInputStyle(Center);
                heroName=GUI.TextField(new Rect(x+5,412,198,36),heroName??"",18,nameStyle);
                seed=GUI.TextField(new Rect(x+225,412,153,36),seed,11,seedStyle);
                if(Button(x,464,166,43,hardcore?"Hardcore   /   On":"Hardcore   /   Off",hardcore))
                    hardcore=!hardcore;
                Label(x+183,459,w-183,51,hardcore?"Permanent death. You cannot respawn.":"Death costs the haul. Your character survives.",15,hardcore?Ember:Grey,Left,false,true);
                if(Primary(x,534,w,60,"Enter Market Square"))
                {
                    string rawSeed=(seed ?? "").Trim();
                    int parsed=0;
                    if(rawSeed.Length>0&&(!int.TryParse(rawSeed,out parsed)||parsed<=0))
                        Notify("Enter a positive 32-bit integer or leave the seed empty.");
                    else
                        actions.Create?.Invoke(save,heroName,hardcore,rawSeed.Length==0?null:parsed);
                }
            }
            else
            {
                bool fallen=hero.Hardcore&&hero.IsDead;
                Label(x,382,w,37,fallen?"In memoriam":hero.Name,23,White,Left,true);
                Label(x,423,w,30,$"Level {hero.Level}    /    {hero.Gold:N0} gold    /    Seed {SaveData.ActiveDistrictSeed(file.Seed, hero.DistrictRoll)}",16,Grey,Left);
                DeleteSlot();
                if(!fallen&&Primary(x,534,w,60,"Continue expedition"))actions.Load?.Invoke(save);
            }
            if(Button(x,615,127,42,"Options")) Request(PanelId.Options);
            if(Button(x+136,615,127,42,"Controls")) Request(PanelId.Controls);
            if(Button(x+272,615,111,42,"Quit")) actions.Quit?.Invoke();
            Label(x,666,w,25,"PLAYTEST     /     "+BuildId,13,Grey,Left,true);

            Label(573,514,625,43,"Bring it home",29,White,Left,true);
            Fill(573,564,635,1,A(Gold,.56f));
            Guide(573,UiArt.Star,"Explore","Venture north from the Safe Haven. Climb rooftops to scout.");
            Guide(794,UiArt.Bag,"Gather",$"Press {Key(BindAction.Interact)} to loot. Open your bag with {Key(BindAction.Inventory)} to salvage junk.");
            Guide(1014,ArchGlyph,"Extract",$"Press {Key(BindAction.Interact)} at the Safe Haven arch or a rare wild waystone.");
            void Guide(int left,string glyph,string heading,string body)
            {
                Icon(glyph,left,582,26,Gold);
                Label(left+35,578,162,34,heading,19,Gold,Left,true);
                Label(left,618,201,85,body,16,White,TextAnchor.UpperLeft,false,true);
            }
            void DeleteSlot()
            {
                if(!Button(x,463,w,43,confirm=="delete"?"Permanently delete slot "+(save+1)+"?":"Delete character"))return;
                if(confirm=="delete"){confirm=null; actions.Delete?.Invoke(save);}
                else confirm="delete";
            }
        }

        void ExpeditionMenu()
        {
            bool dead=d.State==GameState.Dead;
            bool memorial=dead&&d.Hero.Hardcore;
            Card(208,113,864,494);
            Seal(292,191,40,dead?UiArt.Skills[14]:ArchGlyph,dead?Ember:Gold);
            Label(365,151,645,50,dead?(memorial?"In memoriam":d.RunFailure??"Expedition lost"):"Expedition paused",32,White,Left,true);
            if(d.Camera && d.Layout.Rooms.Count>0) LocatePlayer();
            string district=chart?.Layout==d.Layout && chart!=null ? City(chart.Here).ToUpperInvariant()+"   /   "+Place(chart.Here) : d.AreaName;
            Label(365,203,650,28,$"{d.Hero.Name}    /    Lv {d.Hero.Level}    /    {district}",17,Grey,Left);
            Fill(248,264,784,1,Border);
            Label(249,279,395,30,dead?"UNBANKED  HAUL  LOST":d.Away?"RETURN  TO  AN  ARCH":"SAFE  HAVEN",15,dead?Ember:Gold,Left,true);
            string text=memorial?"Hardcore characters cannot respawn. Your memorial remains in this slot.":
                dead?"Your last banked progress is safe. Start again from Market Square.":
                d.Away?$"Press {Key(BindAction.Interact)} at the Safe Haven arch or a rare wild waystone arch in the ruins to keep your finds. Leaving now forfeits this run.":
                $"Cross north into the wild outskirts to start a 20-minute expedition. Open your journal with {Key(BindAction.Journal)} to check your contract.";
            Label(249,322,372,125,text,18,White,TextAnchor.UpperLeft,false,true);
            Label(249,470,375,30,$"{d.RunFinds} pickups    /    {d.RunKills} kills",17,Teal,Left);
            Label(249,508,376,30,$"Seed {d.Layout.Seed}     /     {BuildId}",16,Grey,Left);
            if(Button(249,551,367,33,"Copy playtest details"))
            {
                string timerText = d.Options.RelaxedVaultTimer ? Clock(d.DistrictSeconds) + " (Relaxed)" : Clock(d.DistrictSeconds);
                float feetY = d.Camera ? d.Camera.transform.position.y - 1.62f : 0f;
                GUIUtility.systemCopyBuffer = BuildStamp.FormatTelemetry(Application.platform, d.Layout.Seed, district, feetY, d.Contract, timerText, d.RunFinds, d.RunKills);
                Notify("Copied build, seed and expedition details");
            }
            if(dead)
            {
                if(!memorial&&Primary(669,322,361,55,"Return to market"))actions.Respawn?.Invoke();
                if(Button(669,394,361,48,"Return to title"))actions.ReturnToTitle?.Invoke();
                return;
            }
            if(Primary(669,288,361,54,"Resume")) Request(PanelId.None);
            if(Button(669,354,361,42,"Controls"))Request(PanelId.Controls);
            if(Button(669,406,361,42,"Options"))Request(PanelId.Options);
            if(Button(669,458,361,42,d.Away?"Bank at the return arch to save":"Save game",false,!d.Away))actions.Save?.Invoke();
            if(Button(669,510,361,42,d.Away?(confirm=="leave"?"Confirm  /  Forfeit unbanked haul":"Abandon run and return to title"):"Return to title"))
            {
                if(d.Away&&confirm!="leave")confirm="leave";
                else actions.ReturnToTitle?.Invoke();
            }
        }
    }
}
