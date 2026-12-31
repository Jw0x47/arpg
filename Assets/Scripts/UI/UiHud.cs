using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        readonly List<(DamageNumberEvent e,float time,int lane)> numbers = new();
        readonly List<(ThreatIndicatorEvent e,float until)> threats = new();
        float hitUntil, castUntil, streak;
        bool crit;
        int kills, lane;
        static readonly Color[] Elements = { White, Ember, Blue, Gold, Hex(0xc896ff) };
        static readonly Color[] Bottles = { Red, Blue, Teal, Grey, Hex(0xd694ff) };
        static readonly string[] ShortSkills = { "Cleave","Slam","Cyclone","Bash","Thrust","Phantom","Rain","Throw","Trap",
            "Fireball","Chain","Spike","Nova","Beam","Sentinel","Leap","Blink","Whirl" };

        void Damage(DamageNumberEvent e)
        {
            if (numbers.Count>=48) numbers.RemoveAt(0);
            numbers.Add((e,Time.time,lane++%5));
        }
        void Threat(ThreatIndicatorEvent e)
        {
            if (threats.Count>=16) threats.RemoveAt(0);
            threats.Add((e,Time.time+Mathf.Max(.4f,e.Duration)));
        }
        void Kill(MonsterKilledEvent e)
        {
            kills=Time.time<streak ? kills+1 : 1;
            streak=Time.time+4;
        }
        void Cast(SkillCastEvent e) => castUntil=Time.time+.24f;
        void Hit(HitEvent e)
        {
            if (e.Hit.Faction!=Faction.Player || e.Result.DamageDealt<=0) return;
            crit=(e.Hit.Flags & HitFlags.Critical)!=0;
            hitUntil=Time.time+.19f;
        }

        void Hud()
        {
            var hero=d.Hero;
            if (d.Camera)
            {
                if (!OverlayMap) { CombatText(); Map(false); }
            }
            if (!OverlayMap) Reticle();
            Fill(21,23,292,76,A(Ink,.77f));
            Fill(21,23,3,76,Gold);
            Label(37,28,264,26,d.AreaName ?? Words(hero.Act),19,Gold,Left,true);
            Label(37,54,264,42,d.Objective,15,White,TextAnchor.UpperLeft,false,true);
            if (d.State==GameState.Rift)
            {
                Fill(21,99,292,24,Ink);
                Fill(21,99,292*Mathf.Clamp01(d.RiftProgress),24,Tint(Teal,.48f));
                Label(21,99,292,24,$"RIFT   {d.RiftProgress:P0}",14,White);
            }
            Label(23,129,310,36,d.Status,16,Teal,Left);
            if (!OverlayMap && kills>=3 && Time.time<streak)
            {
                Label(390,113,500,35,$"{kills}   M A S S A C R E",21,Gold,Center,true);
                Fill(565,148,150*(streak-Time.time)/4,2,Ember);
            }
            var enemy=d.Target;
            if (enemy!=null && enemy.Life>0)
            {
                Color c=enemy.Rank switch { MonsterRank.Champion=>Blue,MonsterRank.Boss=>Ember,
                    MonsterRank.Rare=>Gold,_=>White };
                string tags="";
                if (enemy.Affixes!=null)
                    foreach (var affix in enemy.Affixes) tags+=(tags.Length>0?"   •   ":"")+Words(affix);
                if (enemy.Phase>0) tags="Phase "+enemy.Phase+"   "+tags;
                Fill(407,18,466,tags==""?53:78,A(Ink,.84f));
                Label(420,20,400,32,enemy.Name,21,c,Left,true);
                float f=Mathf.Clamp01(enemy.Life/Mathf.Max(1,enemy.MaxLife));
                Label(805,20,54,32,$"{Mathf.CeilToInt(f*100)}%",16,White,Right);
                Fill(421,54,438,9,Tint(Red));
                Fill(421,54,438*f,9,Hex(0xc23634));
                Fill(421,54,438*f,2,Red);
                Diamond(416,58,6,c); Diamond(864,58,6,c);
                Label(413,64,454,29,tags,15,Gold);
            }
            if (!OverlayMap && !string.IsNullOrEmpty(d.Prompt))
            {
                Frame(447,477,386,38,Ink,Gold);
                Label(456,477,368,38,"[ G ]    "+d.Prompt,17,White);
            }
            Belt();
            if (OverlayMap && d.Camera) Map(true);
        }

        void Belt()
        {
            var h=d.Hero;
            Fill(336,599,608,104,A(Ink,.87f));
            Fill(336,599,608,1,Gold);
            for (int i=0;i<6;i++)
            {
                int x=429+i*72;
                var gem=h.SkillBar[i];
                var c=gem.HasSkill?Classes[(int)gem.Skill/6]:Grey;
                Frame(x,589,62,65,gem.HasSkill?Tint(c):Ink,gem.HasSkill?Gold:Border);
                if (gem.HasSkill)
                {
                    Icon(UiArt.Skills[(int)gem.Skill],x+13,605,36,c);
                    if (d.Cooldowns[i]>0)
                    {
                        Image(art.Sweep(d.Cooldowns[i]/Mathf.Max(.01f,d.CooldownDurations[i])),
                            x+1,590,60,63,A(Ink,.8f));
                        Fill(x+7,610,48,26,Ink);
                        Label(x,605,62,36,Mathf.Max(.1f,d.Cooldowns[i]).ToString("0.0"),18,White,Center,true);
                    }
                    for (int j=0;j<3;j++) Diamond(x+19+j*12,646,4,j<gem.Supports.Count?Teal:Ink);
                    Label(x-3,654,68,22,ShortSkills[(int)gem.Skill],14,White);
                }
                Label(x,587,62,22,((SkillSlot)i).ToString(),14,Gold,Center,true);
            }
            for (int i=0;i<5;i++)
            {
                int x=525+i*47;
                var color=h.FlaskCharges[i]>0?Bottles[i]:Grey;
                Frame(x,539,42,44,Ink,Tint(color,.6f));
                Icon(UiArt.Flask,x+9,542,27,color);
                Label(x-1,536,16,21,(i+1).ToString(),13,White);
                int cap=d.FlaskCapacity[i]>0?d.FlaskCapacity[i]:3;
                for(int j=0;j<cap;j++) Fill(x+5+32f*j/cap,573,32f/cap-2,4,j<h.FlaskCharges[i]?color:Tint(Grey));
            }
            Orb(352,h.Life,d.Stats.MaxLife,Red,"LIFE");
            Orb(928,h.Mana,d.Stats.MaxMana,Blue,"MANA");
            if (d.Stats.MaxWard>0) Label(282,542,140,27,$"Ward  {h.Ward:0}",16,Teal);
            Fill(426,682,428,6,Tint(Gold));
            Fill(426,682,428*Mathf.Clamp01(d.ExperienceFraction),6,Gold);
            Label(425,690,430,26,$"Lv {h.Level}    •    {d.ExperienceFraction:P0} XP"+
                (h.ParagonLevel>0?$"    •    Paragon {h.ParagonLevel}":""),14,White);
            Fill(12,650,255,58,A(Ink,.76f));
            Fill(1013,650,255,58,A(Ink,.76f));
            Label(22,653,236,25,"Z    Loot    /    "+h.LootFilter.ToString().Replace("Plus","+"),15,Gold,Left);
            Label(22,679,239,25,"I    Gear       K    Gems",15,White,Left);
            Label(1021,653,236,25,"P    Passives       J    Journal",15,White,Right);
            Label(1021,679,236,25,"Esc    Menu       F1    Options",15,Grey,Right);
        }

        void Orb(float cx,float value,float max,Color color,string name)
        {
            float f=Mathf.Clamp01(value/Mathf.Max(1,max));
            Dot(cx,634,140,Border); Dot(cx,634,134,Ink);
            Image(art.Ring,cx-65,569,130,130,Gold);
            Dot(cx,634,122,Tint(color,.13f));
            if (f>0)
            {
                GUI.color=Tint(color,.78f);
                GUI.DrawTextureWithTexCoords(new Rect(cx-61,695-122*f,122,122*f),art.Disc,new Rect(0,0,1,f));
                GUI.color=Color.white;
                float dx=61*Mathf.Sqrt(4*f*(1-f));
                Fill(cx-dx,695-122*f,dx*2,2,color);
            }
            Image(art.Glass,cx-61,573,122,122,White);
            Diamond(cx,569,7,Gold);
            Diamond(cx,699,7,Gold);
            Label(cx-56,601,112,22,name,14,White,Center,true);
            Label(cx-56,620,112,32,$"{Mathf.CeilToInt(value)}",26,White,Center,true);
            Label(cx-56,650,112,21,$"/ {max:0}",15,White);
        }

        void Reticle()
        {
            float gap=7+Mathf.Max(0,castUntil-Time.time)*34;
            Dot(640,360,5,Ink);
            Dot(640,360,3,White);
            for (int i=0;i<4;i++)
            {
                float t=i*Mathf.PI/2;
                float x=Mathf.Cos(t),y=Mathf.Sin(t);
                Line(640+x*gap,360+y*gap,640+x*(gap+8),360+y*(gap+8),Ink,4);
                Line(640+x*gap,360+y*gap,640+x*(gap+8),360+y*(gap+8),White,2);
                if (Time.time<hitUntil) Line(640+(x-y)*9,360+(x+y)*9,
                    640+(x-y)*16,360+(x+y)*16,crit?Gold:Red,crit?4:2);
            }
            for(int i=threats.Count-1;i>=0;i--)
            {
                var (e,until)=threats[i];
                if (until<=Time.time) { threats.RemoveAt(i); continue; }
                if (!d.Camera) continue;
                Vector3 delta=e.SourcePosition-d.Camera.transform.position;
                float angle=Mathf.Atan2(delta.x,delta.z)-d.Camera.transform.eulerAngles.y*Mathf.Deg2Rad;
                float radius=e.DamageTaken?102:122;
                Color c=A(e.DamageTaken?Red:Gold,Mathf.Clamp01((until-Time.time)*5));
                Vector2 Point(float a) => new(640+radius*Mathf.Sin(a),360-radius*Mathf.Cos(a));
                for(int j=-5;j<5;j++)
                {
                    Vector2 p=Point(angle+j*.069f), q=Point(angle+(j+1)*.069f);
                    Line(p.x,p.y,q.x,q.y,c,(6-Mathf.Abs(j+.5f))*(1+Mathf.Clamp01(e.Intensity)));
                }
            }
        }

        bool Project(Vector3 pos,out Vector2 point)
        {
            var p=d.Camera.WorldToScreenPoint(pos);
            float s=Mathf.Min(Screen.width/1280f,Screen.height/720f);
            point=new Vector2(640+(p.x-Screen.width*.5f)/s,360-(p.y-Screen.height*.5f)/s);
            return p.z>0 && point.x>0 && point.x<1280 && point.y>0 && point.y<720;
        }

        readonly List<Rect> plates = new();
        void CombatText()
        {
            plates.Clear();
            foreach(var m in d.Markers)
            {
                if (string.IsNullOrEmpty(m.Label) || (m.Position-d.Camera.transform.position).sqrMagnitude>225 ||
                    !Project(m.Position,out var p)) continue;
                Rect rect=new(p.x-101,p.y-12,202,24);
                for(int i=0;i<plates.Count;i++)
                    if (rect.Overlaps(plates[i])) { rect.y-=26; i=-1; }
                if (rect.y<98 || rect.y>552) continue;
                plates.Add(rect);
                Fill(rect.x,rect.y,202,24,A(Ink,.84f));
                Label(rect.x+3,rect.y,196,24,m.Label,15,m.Symbol==MapSymbol.Loot?Rarities[(int)m.Rarity]:White);
                if (plates.Count>=12) break;
            }
            for(int i=numbers.Count-1;i>=0;i--)
            {
                var (e,start,offset)=numbers[i];
                float age=Time.time-start;
                if (age>1.1f) { numbers.RemoveAt(i); continue; }
                Vector2 p=new(640,484);
                if (!e.OnPlayer && !Project(e.Position+Vector3.up*(.35f+age),out p)) continue;
                p.x+=(offset-2)*27;
                p.y-=age*50+offset%2*19;
                Color color=e.Healing?Teal:e.OnPlayer?Red:e.Critical?Gold:Elements[(int)e.Element];
                string amount=(e.Healing?"+":e.OnPlayer?"-":"")+Mathf.CeilToInt(e.Amount)+(e.Critical?"!":"");
                if (e.Ailment.HasValue) amount+="  "+e.Ailment;
                Label(p.x-104,p.y-21,208,42,amount,e.Critical?28:20,A(color,Mathf.Clamp01((1.1f-age)*4)),Center,true);
            }
        }

        // GUI.matrix rotates the IMGUI clipping rectangle as well as its contents.
        // Sample the floors into a fixed-size texture to keep corners inside the bezel.
        Texture2D floorPlan;
        const int MapWidth=201, MapHeight=177;
        readonly Color32[] tileColors=new Color32[MapWidth*MapHeight];

        void MiniFloors(DungeonLayoutData layout, System.Func<Vector3,Vector2> at, float yaw, float scale)
        {
            floorPlan ??= new Texture2D(MapWidth,MapHeight,TextureFormat.RGBA32,false)
                { hideFlags=HideFlags.HideAndDontSave };
            System.Array.Clear(tileColors,0,tileColors.Length);
            void Quad(Vector2 center, float w, float h, float angle, Color fill, Color border)
            {
                float c=Mathf.Cos(angle), s=Mathf.Sin(angle);
                float dx=Mathf.Abs(w*c)+Mathf.Abs(h*s), dy=Mathf.Abs(w*s)+Mathf.Abs(h*c);
                int x0=Mathf.Max(0,Mathf.FloorToInt(center.x-dx));
                int y0=Mathf.Max(0,Mathf.FloorToInt(center.y-dy));
                int x1=Mathf.Min(MapWidth,Mathf.CeilToInt(center.x+dx));
                int y1=Mathf.Min(MapHeight,Mathf.CeilToInt(center.y+dy));
                Color32 inside=fill,edge=border;
                for(int y=y0;y<y1;y++)
                for(int x=x0;x<x1;x++)
                {
                    float u=x+.5f-center.x,v=y+.5f-center.y;
                    float inset=Mathf.Min(w-Mathf.Abs(u*c+v*s),h-Mathf.Abs(v*c-u*s));
                    if(inset>=0) tileColors[(MapHeight-1-y)*MapWidth+x]=inset<1?edge:inside;
                }
            }
            foreach(var link in layout.Connections)
            {
                Vector2 a=at(link.Start), b=at(link.End), v=b-a;
                Color c=link.Type==ConnectionType.Stairs?Gold:Grey;
                Quad((a+b)*.5f,v.magnitude*.5f,scale*2,Mathf.Atan2(v.y,v.x),Tint(c,.4f),c);
            }
            foreach(var room in layout.Rooms)
            {
                var halves=room.Size*(.5f*scale);
                Color c=room.Type==RoomType.Boss?Ember:Grey;
                Quad(at(room.Center),halves.x,halves.z,-yaw,Tint(c,.28f),c);
            }
            floorPlan.SetPixels32(tileColors);
            floorPlan.Apply(false);
            Image(floorPlan,0,0,MapWidth,MapHeight,White);
        }

        void Map(bool large)
        {
            float x=large?187:1057,y=large?109:23,w=large?906:MapWidth,h=large?391:MapHeight;
            Fill(x,y,w,h,A(Ink,large?.70f:.83f));
            GUI.BeginGroup(new Rect(x,y,w,h));
            var camera=d.Camera.transform;
            var layout=d.Layout;
            float scale=3.35f, yaw=large?0:camera.eulerAngles.y;
            Vector3 origin=camera.position;
            if (large && layout!=null)
            {
                Bounds bounds=new(origin,Vector3.one);
                foreach(var room in layout.Rooms) bounds.Encapsulate(new Bounds(room.Center,room.Size));
                scale=Mathf.Min((w-56)/bounds.size.x,(h-56)/bounds.size.z);
                origin=bounds.center;
            }
            float rad=yaw*Mathf.Deg2Rad, cos=Mathf.Cos(rad), sin=Mathf.Sin(rad);
            Vector2 At(Vector3 world)
            {
                var p=(world-origin)*scale;
                return new Vector2(w*.5f+p.x*cos-p.z*sin,h*.5f-p.z*cos-p.x*sin);
            }
            if (!large && layout!=null) MiniFloors(layout,At,rad,scale);
            else if (layout!=null)
            {
                foreach(var link in layout.Connections)
                {
                    var a=At(link.Start); var b=At(link.End);
                    Line(a.x,a.y,b.x,b.y,link.Type==ConnectionType.Stairs?Gold:Grey,Mathf.Max(2,4*scale));
                }
                foreach(var room in layout.Rooms)
                {
                    var p=At(room.Center);
                    var s=room.Size*scale;
                    Color c=room.Type==RoomType.Boss?Ember:Grey;
                    Frame(p.x-s.x/2,p.y-s.z/2,s.x,s.z,Tint(c,.32f),c);
                }
            }
            foreach(var m in d.Markers)
            {
                var p=At(m.Position);
                if (p.x<5 || p.y<5 || p.x>w-5 || p.y>h-5) continue;
                switch(m.Symbol)
                {
                    case MapSymbol.Enemy: Dot(p.x,p.y,5,Red); break;
                    case MapSymbol.Boss: Diamond(p.x,p.y,8,Ember); break;
                    case MapSymbol.Elite: Diamond(p.x,p.y,5,Gold); break;
                    case MapSymbol.Loot:
                        if (m.Rarity>=Rarity.Legendary) Icon(UiArt.Star,p.x-9,p.y-9,18,Rarities[(int)m.Rarity]);
                        break;
                    case MapSymbol.Chest: Fill(p.x-3,p.y-3,7,7,Gold); break;
                    case MapSymbol.Exit:
                    case MapSymbol.Waypoint: Icon(UiArt.Crystal,p.x-9,p.y-9,18,Teal); break;
                    default: Diamond(p.x,p.y,5,m.Symbol==MapSymbol.Shrine?Blue:White); break;
                }
            }
            var player=At(camera.position);
            float angle=large?camera.eulerAngles.y*Mathf.Deg2Rad:0;
            var forward=new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));
            var tip=player+forward*9;
            var side=new Vector2(-forward.y,forward.x)*6;
            var left=player-forward*6-side;
            var right=player-forward*6+side;
            Line(left.x,left.y,tip.x,tip.y,Teal,4);
            Line(right.x,right.y,tip.x,tip.y,Teal,4);
            GUI.EndGroup();
            Fill(x,y,w,1,Gold); Fill(x,y+h,w,1,Gold);
            Fill(x,y,1,h,Gold); Fill(x+w,y,1,h,Gold);
            if (large)
            {
                Fill(x,y+h+1,w,32,A(Ink,.85f));
                Label(x,y+h+1,w,32,"Teal   Waypoint / Exit      •      Red   Enemy      •      Gold   Elite / Chest      •      Star   Treasure",16,White);
            }
            else Label(x,y+h+2,w,25,"Tab   /   Map",14,Gold,Right);
        }
    }
}
