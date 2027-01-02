using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        int save;
        bool hardcore;
        string heroName = "Wayfarer", seed = "", confirm;
        BindAction? rebindingAction;

        static readonly (int w, int h)[] ResolutionPresets =
            { (1280, 720), (1600, 900), (1920, 1080), (2560, 1440) };

        static readonly BindAction[] LeftBindings =
        {
            BindAction.Interact, BindAction.Inventory, BindAction.Abilities, BindAction.Character,
            BindAction.Workshop, BindAction.Journal, BindAction.Map, BindAction.LootFilter
        };

        static readonly BindAction[] RightBindings =
        {
            BindAction.Dash, BindAction.Potion, BindAction.Tonic, BindAction.Elixir,
            BindAction.Ability1, BindAction.Ability2, BindAction.Ability3, BindAction.Ability4
        };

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
                    string rawSeed = (seed ?? "").Trim();
                    int parsed = 0;
                    if (rawSeed.Length > 0 && (!int.TryParse(rawSeed, out parsed) || parsed <= 0))
                        Notify("Enter a positive 32-bit integer or leave the seed empty.");
                    else
                        actions.Create?.Invoke(save, heroName, hardcore, rawSeed.Length == 0 ? null : parsed);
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
                    o.FieldOfView=Slider(132,"Field of view",o.FieldOfView,75,110);
                    o.MouseSensitivity=Slider(174,"Mouse sensitivity",o.MouseSensitivity,.1f,8);
                    o.MasterVolume=Slider(216,"Master volume",o.MasterVolume,0,1);
                    o.EffectsVolume=Slider(258,"Effects volume",o.EffectsVolume,0,1);
                    o.MusicVolume=Slider(300,"Music volume",o.MusicVolume,0,1);
                    o.TextScale=Slider(342,"Text scale",o.EffectiveTextScale,.9f,1.25f,$"{Mathf.RoundToInt(o.EffectiveTextScale*100)}%");
                    if (Button(355,392,274,40,$"Resolution   {o.EffectiveWidth}×{o.EffectiveHeight}"))
                    {
                        int idx = Array.FindIndex(ResolutionPresets, r => r.w == o.EffectiveWidth && r.h == o.EffectiveHeight);
                        var next = ResolutionPresets[(idx + 1) % ResolutionPresets.Length];
                        o.ScreenWidth = next.w;
                        o.ScreenHeight = next.h;
                    }
                    if (Button(650,392,275,40,o.Fullscreen?"Display   Fullscreen":"Display   Windowed",o.Fullscreen))
                        o.Fullscreen=!o.Fullscreen;
                    if (Button(355,442,274,40,"Head bob   "+(o.HeadBob?"On":"Off"),o.HeadBob)) o.HeadBob=!o.HeadBob;
                    if (Button(650,442,275,40,"Invert Y   "+(o.InvertY?"On":"Off"),o.InvertY)) o.InvertY=!o.InvertY;
                    string timerLabel=d.ExpeditionName!=null?"Relaxed Expedition Timer   ":"Relaxed Vault Timer   ";
                    if (Button(355,492,570,40,timerLabel+(o.RelaxedVaultTimer?"On":"Off"),o.RelaxedVaultTimer))
                        o.RelaxedVaultTimer=!o.RelaxedVaultTimer;
                    if (GUI.changed || Event.current.type==EventType.Used) actions.ApplyOptions?.Invoke(o);
                }
                else
                {
                    var o = d.Options;
                    if (rebindingAction.HasValue)
                    {
                        var ev = Event.current;
                        if (ev.type == EventType.KeyDown)
                        {
                            if (ev.keyCode == KeyCode.Escape) { rebindingAction = null; ev.Use(); }
                            else if (ev.keyCode != KeyCode.None)
                            {
                                o.SetKey(rebindingAction.Value, ev.keyCode);
                                rebindingAction = null;
                                actions.ApplyOptions?.Invoke(o);
                                ev.Use();
                            }
                        }
                        else if (ev.type == EventType.MouseDown && ev.button is >= 1 and <= 4)
                        {
                            o.SetKey(rebindingAction.Value, KeyCode.Mouse0 + ev.button);
                            rebindingAction = null;
                            actions.ApplyOptions?.Invoke(o);
                            ev.Use();
                        }
                    }
                    for (int row = 0; row < LeftBindings.Length; row++)
                    {
                        BindRow(355, 132 + row * 40, LeftBindings[row]);
                        BindRow(647, 132 + row * 40, RightBindings[row]);
                    }
                    void BindRow(float rx, float ry, BindAction action)
                    {
                        bool waiting = rebindingAction == action;
                        bool hover = Over(rx, ry, 278, 36);
                        Frame(rx, ry, 278, 36, waiting ? Tint(Teal, .25f) : hover ? Tint(Gold, .14f) : Ink,
                            waiting ? Teal : hover ? Gold : Border);
                        Label(rx + 10, ry, 152, 36, BindLabel(action), 15, White, Left);
                        Label(rx + 166, ry, 102, 36, waiting ? "Press key..." : o.KeyLabel(action), 15,
                            waiting ? Teal : Gold, Right, true);
                        if (Click(rx, ry, 278, 36)) rebindingAction = waiting ? null : action;
                    }
                    Label(355,456,570,24,"WASD Move  •  Mouse Look  •  Shift Sprint  •  Space Jump  •  LMB Attack",14,Grey);
                    Label(355,480,570,26,rebindingAction.HasValue
                        ? "Press any key or mouse button to bind (Esc cancels)"
                        : (d.ExpeditionName!=null?"Click a control to rebind. Esc pauses, F1 opens Options.":"Click a control to rebind. H / Shift+H Hunter Sense, Esc / F1 menus."),
                        14,rebindingAction.HasValue?Teal:Grey);
                    if (Button(355,520,570,42,"Reset defaults"))
                    {
                        o.ResetBindings();
                        rebindingAction = null;
                        actions.ApplyOptions?.Invoke(o);
                    }
                }
                if (Button(355,580,570,48,"Back",true))
                {
                    rebindingAction = null;
                    Request(d.State==GameState.Title?PanelId.None:PanelId.Pause);
                }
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

        string BindLabel(BindAction action) => action switch
        {
            BindAction.Interact => d.ExpeditionName != null ? "Interact / Bank" : "Interact",
            BindAction.Inventory => "Inventory",
            BindAction.Abilities => "Abilities",
            BindAction.Character => d.ExpeditionName != null ? "Character" : "Passives",
            BindAction.Workshop => d.ExpeditionName != null ? "Workshop" : "Altar / Bingo",
            BindAction.Journal => d.ExpeditionName != null ? "Journal" : "Vault Bingo",
            BindAction.Map => "Map",
            BindAction.LootFilter => "Loot filter",
            BindAction.Dash => "3D Dash",
            BindAction.Potion => "Healing potion",
            BindAction.Tonic => "Tonic",
            BindAction.Elixir => "Elixir",
            BindAction.Ability1 => "Ability 1",
            BindAction.Ability2 => "Ability 2",
            BindAction.Ability3 => "Ability 3",
            BindAction.Ability4 => "Ability 4",
            _ => action.ToString()
        };

        float Slider(float y,string name,float value,float min,float max,string format=null)
        {
            Label(355,y,192,34,name,17,White,Left);
            Label(835,y,90,34,format ?? value.ToString("0.##"),17,Gold,Right);
            return GUI.HorizontalSlider(new Rect(566,y+8,264,22),value,min,max);
        }
    }
}
