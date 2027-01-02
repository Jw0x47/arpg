using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI : MonoBehaviour
    {
        UiData d;
        UiActions actions;
        UiArt art;
        IGameEventBus bus;
        GUIStyle type, seedStyle, nameStyle;
        static readonly Dictionary<string,string> names = new();
        static readonly Color
            Ink = Hex(0x090e16), PanelColor = Hex(0x172231), Border = Hex(0x715535),
            Gold = Hex(0xf2c779), White = Hex(0xfff3db), Grey = Hex(0xadbbca),
            Ember = Hex(0xff8850), Teal = Hex(0x6de1cf), Red = Hex(0xff6058), Blue = Hex(0x71bcff);
        static readonly Color[] Rarities = {White, Blue, Gold, Ember, Hex(0x65ed91), Hex(0xff466b)};
        const TextAnchor Center = TextAnchor.MiddleCenter, Left = TextAnchor.MiddleLeft, Right = TextAnchor.MiddleRight;
        string message;
        float messageUntil;

        public PanelId Panel { get; private set; }
        public bool OverlayMap { get; set; }
        public bool IsRebinding => rebindingAction.HasValue;
        public bool BlocksGameplay => Panel != PanelId.None || d == null ||
            d.State is not (GameState.Sanctuary or GameState.Dungeon or GameState.Rift);

        public void Bind(UiData data, UiActions handlers, IGameEventBus events = null)
        {
            Disconnect();
            d = data;
            actions = handlers;
            bus = events;
            bus?.Subscribe<PlayerDamagedEvent>(Hurt);
            bus?.Subscribe<DamageNumberEvent>(Damage);
            bus?.Subscribe<ThreatIndicatorEvent>(Threat);
            bus?.Subscribe<MonsterKilledEvent>(Kill);
            bus?.Subscribe<SkillCastEvent>(Cast);
            bus?.Subscribe<HitEvent>(Hit);
            Show(PanelId.None);
            OverlayMap = false;
            message = null;
        }

        void Disconnect()
        {
            bus?.Unsubscribe<PlayerDamagedEvent>(Hurt);
            bus?.Unsubscribe<DamageNumberEvent>(Damage);
            bus?.Unsubscribe<ThreatIndicatorEvent>(Threat);
            bus?.Unsubscribe<MonsterKilledEvent>(Kill);
            bus?.Unsubscribe<SkillCastEvent>(Cast);
            bus?.Unsubscribe<HitEvent>(Hit);
            bus = null;
            numbers.Clear();
            threats.Clear();
            streak = hitUntil = castUntil = 0;
            kills = 0;
            hurtPeak = ghostLife = 0;
            latestPickup = null;
        }

        void OnDestroy()
        {
            Disconnect();
            art?.Dispose();
            if (vista) Destroy(vista);
            passiveLinks?.Dispose();
            MiniFloors?.Dispose();
            LargeMapBuffer?.Dispose();
            geoMap?.Dispose();
        }

        public void Show(PanelId panel)
        {
            Panel = panel;
            confirm = null;
            rebindingAction = null;
            if (panel != PanelId.None) OverlayMap = false;
            if (panel == PanelId.Passives) ResetView();
            if (panel == PanelId.Gems) skillIndex = (int)SkillSlot.Q;
            bagIndex = 0;
            pinned = false;
            equipped = -1;
            otherIndex = -1;
            page = 0;
        }

        public void Notify(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 3;
        }

        void Request(PanelId panel)
        {
            if (actions.PanelRequested == null) Show(panel);
            else actions.PanelRequested(panel);
        }

        static Matrix4x4 ScreenMatrix(int width,int height)
        {
            float scale=Mathf.Min(width/1280f,height/720f);
            return Matrix4x4.TRS(new Vector3((width-scale*1280)/2,(height-scale*720)/2),
                Quaternion.identity,Vector3.one*scale);
        }

        void OnGUI()
        {
            if (d == null || Event.current.type == EventType.Layout) return;
            art ??= new UiArt();
            type ??= new GUIStyle {
                font = Ashenfall.Core.RuntimeTypeface.Get(),
                clipping = TextClipping.Clip, richText = false };
            if (Screen.width<=0 || Screen.height<=0) return;
            var previous = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = ScreenMatrix(Screen.width,Screen.height);
            try
            {
                if (Panel != PanelId.None)
                {
                    Fill(-Screen.width, -Screen.height, 1280 + Screen.width*2, 720 + Screen.height*2, A(Ink,.68f));
                    switch (Panel)
                    {
                        case PanelId.Inventory: Inventory(); break;
                        case PanelId.Gems: Abilities(); break;
                        case PanelId.Passives: Passives(); break;
                        case PanelId.Waypoint:
                        case PanelId.Quests:
                        case PanelId.MapDevice: VaultAltar(); break;
                        case PanelId.Crafting:
                        case PanelId.Stash:
                        case PanelId.Vendor:
                        case PanelId.Gambling: Trade(); break;
                        case PanelId.Bingo: if (d.Layout?.IsHarvest == true) DistrictJournal(); else Bingo(); break;
                        case PanelId.BountyTable: Bounties(); break;
                        case PanelId.VaultSummary: if (d.Layout?.IsHarvest == true) DistrictSummary(); else VaultSummary(); break;
                        default: Menu(); break;
                    }
                }
                else if (d.State == GameState.Title) Title();
                else if (d.State == GameState.Loading) Label(0,315,1280,70,"ENTERING   ASHENFALL",28,Gold);
                else if (d.State is GameState.Dead or GameState.Victory or GameState.Paused) Menu();
                else if (d.Hero != null)
                {
                    if (d.Layout?.IsHarvest == true && !OverlayMap &&
                        ((Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F2) || Click(332,4,660,22)))
                    {
                        Event.current.Use();
                        CopyTelemetry();
                    }
                    if (Painting) Hud();
                }
                if (!string.IsNullOrEmpty(message) && Time.unscaledTime < messageUntil)
                {
                    bool map=OverlayMap && Panel==PanelId.None;
                    float x=map?340:330, y=map?2:Panel==PanelId.None?108:24;
                    float w=map?600:620, h=map?24:36;
                    Frame(x,y,w,h,Ink,Gold);
                    Label(x+11,y+1,w-22,h-2,message,map?13:16,White,Center,false,false);
                }
            }
            finally { GUI.matrix = previous; GUI.color = color; }
        }

        static Color Hex(int c) => new Color32((byte)(c >> 16),(byte)(c >> 8),(byte)c,255);
        static Color A(Color c, float alpha) { c.a = alpha; return c; }
        static Color Tint(Color c, float f = .22f) => Color.Lerp(Ink,c,f);
        static string Words(object value)
        {
            string s = value?.ToString() ?? "";
            if (!names.TryGetValue(s, out string result))
                names[s] = result = Regex.Replace(s,"([a-z])([A-Z])","$1 $2").Replace(" Percent"," %");
            return result;
        }

        static bool Painting => Event.current.type == EventType.Repaint;
        static bool Over(float x,float y,float w,float h) => new Rect(x,y,w,h).Contains(Event.current.mousePosition);
        static bool Click(float x,float y,float w,float h)
        {
            if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !Over(x,y,w,h)) return false;
            Event.current.Use();
            GUI.FocusControl(null);
            return true;
        }

        static void Image(Texture2D t,float x,float y,float w,float h,Color c)
        {
            if (!Painting || w <= 0 || h <= 0) return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x,y,w,h),t);
            GUI.color = Color.white;
        }

        static void Fill(float x,float y,float w,float h,Color color) =>
            Image(Texture2D.whiteTexture,x,y,w,h,color);
        void Icon(string path,float x,float y,float size,Color c)
        {
            if (Painting) Image(art.Icon(path),x,y,size,size,c);
        }
        void Dot(float x,float y,float size,Color c) => Image(art.Disc,x-size/2,y-size/2,size,size,c);

        int groupDepth;
        void BeginGroup(Rect rect) { GUI.BeginGroup(rect); groupDepth++; }
        void EndGroup() { GUI.EndGroup(); groupDepth--; }

        void Line(float x,float y,float u,float v,Color c,float weight=1)
        {
            if (!Painting) return;
            var previous = GUI.matrix;
            if (groupDepth!=0) throw new InvalidOperationException("Use UiCanvasBuffer inside clipped groups.");
            float angle=Mathf.Atan2(v-y,u-x)*Mathf.Rad2Deg;
            GUI.matrix=previous*Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,angle),Vector3.one);
            try { Fill(0,-weight/2,new Vector2(u-x,v-y).magnitude,weight,c); }
            finally { GUI.matrix=previous; }
        }

        void Diamond(float x,float y,float radius,Color c) =>
            Image(art.Jewel,x-radius,y-radius,radius*2,radius*2,c);

        void Frame(float x,float y,float w,float h,Color bg,Color edge)
        {
            Fill(x,y,w,h,edge);
            Image(art.Slate,x+1,y+1,w-2,h-2,bg);
        }

        void Card(float x,float y,float w,float h)
        {
            Fill(x+3,y+6,w,h,A(Color.black,.45f));
            Frame(x,y,w,h,PanelColor,Border);
            foreach (float px in new[] {x,x+w})
            foreach (float py in new[] {y,y+h})
            {
                Diamond(px,py,4,Gold);
                Fill(px==x?px:px-24,py,24,1,Gold);
                Fill(px,py==y?py:py-14,1,14,Gold);
            }
        }

        void Label(float x,float y,float w,float h,string text,int size,Color c,
            TextAnchor alignment=Center,bool bold=false,bool wrap=false)
        {
            if (!Painting || string.IsNullOrEmpty(text)) return;
            type.alignment = alignment;
            type.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            type.wordWrap = wrap;
            // Rasterize at monitor resolution. A scaled 14-point atlas looks
            // especially soft at 1440p and 4K. Leave local clipped groups alone.
            var matrix = GUI.matrix;
            float textScale = d?.Options?.EffectiveTextScale ?? 1f;
            float zoom = groupDepth == 0 ? matrix.m00 : 1;
            bool native = zoom > 1.01f && Mathf.Abs(matrix.m01)<.001f && Mathf.Abs(matrix.m11-zoom)<.001f;
            if (native)
            {
                x=Mathf.Round(matrix.m03+x*zoom); y=Mathf.Round(matrix.m13+y*zoom);
                w*=zoom; h*=zoom;
                size=Mathf.RoundToInt(size*zoom*textScale);
            }
            else
            {
                size=Mathf.RoundToInt(size*textScale);
            }
            type.fontSize = size;
            var content = new GUIContent(text);
            if (!wrap)
            {
                float width = type.CalcSize(content).x;
                if (width > w) type.fontSize = Mathf.Max(11,Mathf.FloorToInt(size*w/width));
            }
            if (native) GUI.matrix = Matrix4x4.identity;
            var rect = new Rect(x+1,y+1,w,h);
            if (c!=Ink)
            {
                type.normal.textColor = A(Color.black,c.a*.76f);
                GUI.Label(rect,content,type);
            }
            rect.x--; rect.y--;
            type.normal.textColor = c;
            GUI.Label(rect,content,type);
            if (native) GUI.matrix=matrix;
        }

        bool Button(float x,float y,float w,float h,string text,bool selected=false,bool enabled=true)
        {
            bool hover = enabled && Over(x,y,w,h);
            Color accent = selected ? Gold : Teal;
            Frame(x,y,w,h,hover ? Tint(accent,.38f) : selected ? Tint(Gold,.24f) : Ink,
                hover || selected ? accent : enabled ? Border : Tint(Grey));
            if (selected) Fill(x,y,3,h,Gold);
            Label(x+6,y,w-12,h,text,16,!enabled ? Grey : selected ? Gold : White, Center, selected);
            return enabled && Click(x,y,w,h);
        }

        void Section(float x,float y,float width,string caption)
        {
            Diamond(x+5,y+13,4,Gold);
            Label(x+17,y,width-17,26,caption,14,Gold,Left,true);
            Fill(x,y+29,width,1,Border);
        }

        void DistrictTab(int x,int width,string text,PanelId panel)
        {
            if (Button(x,43,width,34,text,Panel==panel)) Request(panel);
        }

        string Key(BindAction action) => (d?.Options ?? new OptionsData()).KeyLabel(action);

        void Header(string title)
        {
            Card(34,28,1212,664);
            Icon(UiArt.Star,52,41,38,Gold);
            Label(105,37,380,44,title,26,White,Left,true);
            if (d.Layout?.IsHarvest == true)
            {
                DistrictTab(470, 112, $"{Key(BindAction.Inventory)}   Gear",PanelId.Inventory);
                DistrictTab(588, 120, $"{Key(BindAction.Abilities)}   Abilities",PanelId.Gems);
                DistrictTab(714, 126, $"{Key(BindAction.Character)}   Character",PanelId.Passives);
                DistrictTab(846, 126, $"{Key(BindAction.Workshop)}   Workshop",PanelId.Crafting);
                DistrictTab(978, 118, $"{Key(BindAction.Journal)}   Journal",PanelId.Bingo);
                DistrictTab(1102,122, "Esc   Close",PanelId.None);
                Fill(54,90,1170,1,Border);
                return;
            }
            bool vault=d.Layout?.IsVault==true;
            PanelId[] ids = { PanelId.Inventory, PanelId.Gems, PanelId.Passives, vault?PanelId.Bingo:PanelId.Quests };
            string[] tabs = { $"{Key(BindAction.Inventory)}   Gear", $"{Key(BindAction.Abilities)}   Abilities",
                $"{Key(BindAction.Character)}   Passives", vault ? $"{Key(BindAction.Workshop)}   Bingo" : $"{Key(BindAction.Workshop)}   Altar" };
            for (int i=0;i<4;i++)
                if (Button(590+i*130,43,122,34,tabs[i],Panel==ids[i] || (i==3 && Panel is PanelId.Waypoint or PanelId.MapDevice))) Request(ids[i]);
            if (Button(1110,43,114,34,"Esc   Close")) Request(PanelId.None);
            Fill(54,90,1170,1,Border);
        }
    }
}
