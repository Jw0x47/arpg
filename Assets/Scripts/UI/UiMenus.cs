using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        int save;
        bool hardcore;
        string heroName = "Wayfarer", seed = "", confirm;

        public void SelectSlot(int slot, string name = null)
        {
            save = Mathf.Clamp(slot, 0, 2);
            if (name != null) heroName = name;
            confirm = null;
        }

        GUIStyle TextInputStyle(TextAnchor alignment)
        {
            var style = new GUIStyle(GUI.skin.textField) { font = type.font, fontSize = 19, alignment = alignment };
            style.normal.textColor = style.hover.textColor = style.focused.textColor = White;
            return style;
        }

        void Seal(float x,float y,float radius,string symbol,Color c)
        {
            Image(art.Haze,x-2*radius,y-2*radius,4*radius,4*radius,A(c,.8f));
            Image(art.Ring,x-radius,y-radius,2*radius,2*radius,A(c,.32f));
            Dot(x,y,1.7f*radius,Tint(c,.14f));
            for (int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI/4;
                Diamond(x+radius*Mathf.Cos(angle),y+radius*Mathf.Sin(angle),i%2==0?5:3,c);
            }
            Icon(symbol,x-.6f*radius,y-.6f*radius,1.2f*radius,c);
        }

        void Title()
        {
            if (d.ExpeditionName != null) { ExpeditionTitle(); return; }
            Fill(-2000,-2000,5280,4720,A(Ink,.55f));
            Image(art.Edge,0,0,1280,720,A(Ink,.91f));
            Image(art.Haze,205,-360,870,870,A(Ember,.28f));
            // A broken sun behind the wordmark.
            for (int i=-21;i<=21;i++)
            {
                float a=i*.067f;
                float r=i%3==0?148:126;
                Line(640+Mathf.Sin(a)*81,159-Mathf.Cos(a)*81,
                    640+Mathf.Sin(a)*r,159-Mathf.Cos(a)*r,A(Gold,.45f));
            }
            Icon(UiArt.Flame,617,19,46,Gold);
            Label(0,57,1280,86,"A S H E N F A L L",70,White,Center,true);
            Fill(280,157,210,1,Gold);
            Fill(790,157,210,1,Gold);
            Diamond(280,157,5,Gold);
            Diamond(1000,157,5,Gold);
            Label(465,140,350,34,"V A U L T    E X P E D I T I O N S",14,Gold);
            Card(99,201,328,376);
            Section(121,218,284,"CHARACTERS");
            for (int i=0;i<3;i++)
            {
                float y=264+i*100;
                var saved=d.Saves[i]?.Character;
                bool active=save==i;
                bool legacy=d.SaveErrors[i]!=null;
                Frame(120,y,286,84,active ? Tint(Gold,.16f) : Ink,active?Gold:Over(120,y,286,84)?Teal:Border);
                Label(128,y,48,84,"0"+(i+1),23,active?Gold:Grey);
                Label(184,y+10,208,32,legacy?"Legacy save":saved?.Name ?? "Empty slot",19,legacy?Ember:White,Left,true);
                Label(184,y+41,208,29,legacy ? "Incompatible   •   Delete to reuse" : saved==null ? "Create character" :
                    saved.Hardcore && saved.IsDead ? "Fallen   /   Memorial" :
                    $"Lv {saved.Level}" + (saved.Hardcore ? "   •   Hardcore" : "   •   Expedition"),15,legacy || saved?.Hardcore==true?Ember:Grey,Left);
                if (Click(120,y,286,84)) { save=i; confirm=null; }
            }
            var current=d.Saves[save];
            var hero=current?.Character;
            Card(449,201,732,376);
            if (d.SaveErrors[save]!=null)
            {
                Section(473,218,684,"INCOMPATIBLE LEGACY SAVE");
                Seal(815,337,53,UiArt.Flame,Ember);
                Label(525,413,580,85,"This save uses an older format and cannot be loaded. Delete it to create a new Vault Hunter in this slot.",19,White,Center,false,true);
                if (Button(449,602,732,58,"D E L E T E    L E G A C Y    S A V E",true))
                    actions.Delete?.Invoke(save);
            }
            else if (hero==null)
            {
                Section(473,218,684,"CREATE CHARACTER");
                Frame(473,260,684,162,Tint(Gold,.08f),Border);
                Seal(555,341,46,UiArt.Flame,Gold);
                Label(632,278,502,30,"Freeform Vault Hunter",22,White,Left,true);
                Label(632,310,502,24,"Spells   •   Passives   •   Plundered Gear",15,Gold,Left);
                Label(632,340,502,68,"No fixed classes. Shape your build freely by slotting Vault Abilities & Augments (K), charting the Passive Constellation (P), and equipping any weapon or relic you plunder (I).",14,Grey,Left,false,true);
                Label(473,440,170,44,"Character name",16,Grey,Left);
                Frame(648,440,509,44,Ink,Border);
                nameStyle ??= TextInputStyle(Left);
                heroName = GUI.TextField(new Rect(658,443,489,38),heroName ?? "",18,nameStyle);
                if (Button(473,504,266,46,hardcore?"Hardcore   /   Permanent death":"Hardcore   /   Off",hardcore))
                    hardcore=!hardcore;
                Label(757,504,177,46,"World seed  (optional)",16,Grey,Right);
                seedStyle ??= TextInputStyle(Center);
                Frame(950,504,206,46,Ink,Border);
                seed=GUI.TextField(new Rect(953,507,200,40),seed,11,seedStyle);
                if (Button(449,602,732,58,"B E G I N    J O U R N E Y",true))
                {
                    if (seed.Length>0 && !int.TryParse(seed,out _)) Notify("Enter a 32-bit integer or leave the seed empty.");
                    else actions.Create?.Invoke(save,heroName,hardcore,seed.Length==0?null:int.Parse(seed));
                }
            }
            else
            {
                bool fallen=hero.Hardcore && hero.IsDead;
                Section(473,218,684,fallen?"IN MEMORIAM":"CONTINUE JOURNEY");
                var main = hero.Equipment[(int)Slot.MainHand];
                string crest = !ItemData.IsEmpty(main) ? UiArt.Gear(Slot.MainHand, main.Weapon) : UiArt.Flame;
                Seal(815,340,61,crest,hero.Hardcore ? Ember : Gold);
                Label(475,419,680,38,hero.Name,28,White);
                Label(475,462,680,32,$"Level {hero.Level}     •     {d.ExpeditionName ?? "Emberhold Sanctuary"}     •     Seed {current.Seed}",18,Gold);
                if (Button(675,514,280,38,confirm=="delete"?"Confirm permanent deletion":"Delete character"))
                {
                    if (confirm=="delete") { confirm=null; actions.Delete?.Invoke(save); }
                    else confirm="delete";
                }
                if (Button(449,602,732,58,fallen?"FALLEN   IN   HARDCORE":"C O N T I N U E",true,!fallen))
                    actions.Load?.Invoke(save);
            }
            if (Button(99,602,107,58,"Options")) Request(PanelId.Options);
            if (Button(212,602,108,58,"Controls")) Request(PanelId.Controls);
            if (Button(326,602,101,58,"Quit")) actions.Quit?.Invoke();
        }

        void Menu()
        {
            if (Panel is PanelId.Options or PanelId.Controls)
            {
                Card(320,60,640,600);
                Section(355,91,570,Panel==PanelId.Options ? "OPTIONS" : "CONTROLS");
                if (Panel==PanelId.Options)
                {
                    var o=d.Options;
                    o.FieldOfView=Slider(150,"Field of view",o.FieldOfView,75,110);
                    o.MouseSensitivity=Slider(209,"Mouse sensitivity",o.MouseSensitivity,.1f,8);
                    o.MasterVolume=Slider(268,"Master volume",o.MasterVolume,0,1);
                    o.EffectsVolume=Slider(327,"Effects volume",o.EffectsVolume,0,1);
                    o.MusicVolume=Slider(386,"Music volume",o.MusicVolume,0,1);
                    if (Button(355,466,274,47,"Head bob   "+(o.HeadBob?"On":"Off"),o.HeadBob)) o.HeadBob=!o.HeadBob;
                    if (Button(650,466,275,47,"Invert Y   "+(o.InvertY?"On":"Off"),o.InvertY)) o.InvertY=!o.InvertY;
                    if (d.ExpeditionName == null && Button(355,523,570,43,"Relaxed Vault Timer   "+(o.RelaxedVaultTimer?"On":"Off"),o.RelaxedVaultTimer))
                        o.RelaxedVaultTimer=!o.RelaxedVaultTimer;
                    if (GUI.changed || Event.current.type==EventType.Used) actions.ApplyOptions?.Invoke(o);
                }
                else
                {
                    string[] keys={"WASD   /   Mouse","Shift   /   Space","Left Alt   /   V","LMB","RMB   Q   E   F","R   /   1","G   /   Z","Tab   /   B","H   /   Shift + H","I   /   K","P   /   J","Esc   /   F1"};
                    string[] help={"Move   /   Look","Sprint   /   Jump or air-jump","3D dash where you aim","Melee attack or smash containers",
                        "Use four Vault Abilities","Drink healing potion","Interact   /   Cycle loot filter",
                        "Overlay map   /   Vault Bingo","Hunter Sense   /   Change filter","Inventory   /   Abilities and augments",
                        "Passives   /   Vault Altar or Bingo","Pause or close   /   Options"};
                    if (d.ExpeditionName != null)
                    {
                        help[4]="Cast equipped abilities";
                        help[6]="Interact, bank   /   Cycle loot filter";
                        help[7]="District map   /   Journal";
                        keys[8]="I"; help[8]="Inventory and salvage";
                        keys[9]="K"; help[9]="Abilities and augments";
                        help[10]="Character   /   Workshop";
                        keys[5]="R or 1   /   C   /   X";
                        help[5]="Potion   /   Tonic   /   Elixir";
                    }
                    for (int i=0;i<keys.Length;i++)
                    {
                        Label(355,132+34*i,230,34,keys[i],17,Gold,Left,true);
                        Label(588,132+34*i,337,34,help[i],17,White,Right);
                    }
                    Label(355,540,570,27,d.ExpeditionName!=null?"G at the market arch banks your haul and starts a fresh expedition.":"Shields block passively. Bags add space and Magnets extend pickup range.",15,Grey);
                }
                if (Button(355,580,570,48,"Back",true)) Request(d.State==GameState.Title?PanelId.None:PanelId.Pause);
                return;
            }
            if (d.Layout?.IsHarvest==true && d.State!=GameState.Victory) { ExpeditionMenu(); return; }
            Card(416,98,448,524);
            bool dead=d.State==GameState.Dead, won=d.State==GameState.Victory;
            Seal(640,193,54,dead?UiArt.Skills[14]:won?UiArt.Star:UiArt.Flame,dead?Red:Gold);
            Label(436,264,408,46,dead?"Y O U    F E L L":won?"V I C T O R Y":"P A U S E D",30,White);
            if (dead || won)
            {
                bool memorial=dead && d.Hero.Hardcore;
                Label(435,319,410,46,$"{d.Hero.Name}   /   Level {d.Hero.Level}",19,Gold);
                Label(435,370,410,50,memorial?"Hardcore   •   Remembered in the ashes":d.AreaName ?? "Emberhold Sanctuary",18,Grey);
                if (!memorial && Button(460,445,360,54,won?"Continue":"Respawn",true))
                    (won ? actions.ContinueVictory : actions.Respawn)?.Invoke();
                if (Button(460,516,360,54,"Return to title")) actions.ReturnToTitle?.Invoke();
                return;
            }
            if (Button(460,326,360,44,"Resume",true)) Request(PanelId.None);
            if (Button(460,380,360,44,"Save game")) actions.Save?.Invoke();
            if (Button(460,434,360,44,"Options")) Request(PanelId.Options);
            if (Button(460,488,360,44,"Controls")) Request(PanelId.Controls);
            if (Button(460,542,360,44,d.Layout?.IsVault==true?"Abandon vault & return to title":"Return to title")) actions.ReturnToTitle?.Invoke();
        }

        float Slider(float y,string name,float value,float min,float max)
        {
            Label(355,y,192,36,name,18,White,Left);
            Label(835,y,90,36,value.ToString("0.##"),18,Gold,Right);
            return GUI.HorizontalSlider(new Rect(566,y+10,264,24),value,min,max);
        }
    }
}
