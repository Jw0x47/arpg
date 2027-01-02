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
        static readonly Color ImpactCrimson=Hex(0xe30930);
        float hurtStart,hurtPeak,ghostLife,ghostStart;
        Vector3 hurtSource;
        public float HurtFlashAlpha => hurtPeak*Mathf.Clamp01(1-(Time.time-hurtStart)/.55f);
        bool LowLife => d.Hero.Life>0 && d.Hero.Life<d.Stats.MaxLife*.38f;
        float GhostLife => Mathf.Lerp(ghostLife,d.Hero.Life,(Time.time-ghostStart)/.75f);

        void Hurt(PlayerDamagedEvent e)
        {
            float amount=e.DamageDealt+e.Absorbed;
            if(amount<=0) return;
            PreviewHurtFlash(3*amount/Mathf.Max(1,e.MaxLife),e.SourcePosition);
            if(e.DamageDealt>0 && d.Hero!=null)
            {
                ghostLife=Mathf.Max(GhostLife,d.Hero.Life+e.DamageDealt);
                ghostStart=Time.time;
            }
        }

        public void PreviewHurtFlash(float intensity,Vector3 sourceWorldPos)
        {
            hurtPeak=Mathf.Max(HurtFlashAlpha,Mathf.Lerp(.38f,.82f,intensity));
            hurtStart=Time.time;
            hurtSource=sourceWorldPos;
        }

        // Use physical screen edges, including any margins outside the 16:9 HUD.
        void Impact()
        {
            float flash=HurtFlashAlpha;
            if(flash<=0 && !LowLife) return;
            var previous=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            try
            {
                float w=Screen.width,h=Screen.height;
                if(LowLife) Image(art.Edge,0,0,w,h,A(ImpactCrimson,.22f+.14f*Mathf.Sin(Time.time*7)));
                if(flash<=0) return;
                Image(art.Edge,0,0,w,h,A(ImpactCrimson,flash));
                var edge=A(ImpactCrimson,Mathf.Min(1,flash*2.5f));
                Fill(0,0,w,6,edge); Fill(0,h-6,w,6,edge);
                Fill(0,6,6,h-12,edge); Fill(w-6,6,6,h-12,edge);
            }
            finally { GUI.matrix=previous; }
        }

        // Draw on top so the enemy bar and belt cannot hide front or rear hits.
        void ImpactDirection()
        {
            if(!d.Camera || HurtFlashAlpha<=0) return;
            var previous=GUI.matrix;
            try
            {
                var edge=A(ImpactCrimson,Mathf.Min(1,HurtFlashAlpha*2.5f));
                float w=Screen.width,h=Screen.height;
                var eye=d.Camera.transform;
                Vector3 delta=hurtSource-eye.position;
                float angle=Mathf.Atan2(delta.x,delta.z)-eye.eulerAngles.y*Mathf.Deg2Rad;
                var dir=new Vector2(Mathf.Sin(angle),-Mathf.Cos(angle));
                float radius=.5f/Mathf.Max(Mathf.Abs(dir.x)/w,Mathf.Abs(dir.y)/h);
                float scale=Mathf.Min(w/1280,h/720);
                var tip=new Vector2(w/2,h/2)+dir*(radius-14*scale);
                GUI.matrix=Matrix4x4.TRS(tip,Quaternion.Euler(0,0,angle*Mathf.Rad2Deg),Vector3.one*scale);
                Image(art.Above,-19,0,38,32,A(Red,edge.a));
                for(int i=-10;i<10;i++)
                {
                    float x=i*10;
                    Line(x,38+x*x*.0025f,x+10,38+(x+10)*(x+10)*.0025f,edge,12-Mathf.Abs(i+.5f));
                }
            }
            finally { GUI.matrix=previous; }
        }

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
            Impact();
            bool vault=d.Layout?.IsVault==true;
            bool district=d.Layout?.IsHarvest==true && d.Camera && d.Layout.Rooms.Count>0;
            if(district)
            {
                LocatePlayer();
                if(OverlayMap)
                {
                    DistrictMap();
                    ImpactDirection();
                    return;
                }
            }
            if (!OverlayMap && d.Camera)
            {
                CombatText();
                if(vault && d.Vault.HunterSeconds>0) HunterBeacons();
                Map(false);
            }
            if (!OverlayMap) Reticle();
            if(district) DistrictHud();
            else if(vault) VaultHud();
            else
            {
                Fill(21,23,292,76,A(Ink,.77f));
                Fill(21,23,3,76,Gold);
                Label(37,28,264,26,d.AreaName ?? "Emberhold Sanctuary",19,Gold,Left,true);
                Label(37,54,264,42,d.Objective,15,White,TextAnchor.UpperLeft,false,true);
                Label(23,129,310,36,d.Status,16,Teal,Left);
            }
            if (!OverlayMap && kills>=3 && Time.time<streak)
            {
                Label(390,142,500,35,$"{kills}   M A S S A C R E",21,Gold,Center,true);
                Fill(565,177,150*(streak-Time.time)/4,2,Ember);
            }
            var enemy=d.Target;
            if (!OverlayMap && enemy!=null && enemy.Life>0)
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
                Label(456,477,368,38,$"[ {Key(BindAction.Interact)} ]    "+(d.Prompt.StartsWith("G • ")?d.Prompt.Substring(4):d.Prompt),17,White);
            }
            PlunderFeed();
            Belt();
            if (OverlayMap && d.Camera) Map(true);
            ImpactDirection();
        }

        void Belt()
        {
            var h=d.Hero;
            Fill(336,599,608,105,A(Ink,.94f));
            Fill(336,599,608,1,Gold);
            void Tile(int index,SkillSlot slot,string keyText,string name,string icon,Color c)
            {
                int x=426+index*72,i=(int)slot;
                Frame(x,584,68,93,Tint(c,.17f),Tint(c,.7f));
                Icon(icon,x+16,608,36,c);
                if(d.Cooldowns[i]>0 && slot!=SkillSlot.R)
                {
                    Image(art.Sweep(d.Cooldowns[i]/Mathf.Max(.01f,d.CooldownDurations[i])),
                        x+1,585,66,91,A(Ink,.8f));
                    Fill(x+6,613,56,26,Ink);
                    Label(x,613,68,26,Mathf.Max(.1f,d.Cooldowns[i]).ToString("0.0"),18,White,Center,true);
                }
                Label(x,585,68,22,keyText,15,Gold,Center,true);
                Label(x+2,651,64,23,name,14,White);
            }
            Tile(0,SkillSlot.LMB,"LMB","Weapon",UiArt.Gear(Slot.MainHand,Weapon),Gold);
            for(int i=0;i<AbilitySlots.Length;i++)
            {
                var slot=AbilitySlots[i];
                var gem=h.SkillBar[(int)slot];
                string name=!gem.HasSkill?"Empty":gem.Skill switch
                {
                    SkillId.LeapSlam=>"Leap", SkillId.FrostNova=>"Nova", SkillId.Fireball=>"Fireball",
                    SkillId.SpectralThrow=>"Javelin", SkillId.ArcaneBlink=>"Blink", SkillId.ChainLightning=>"Chain", _=>"Empty"
                };
                Tile(1+i,slot,Key(BindAction.Ability1 + i),name,gem.HasSkill?AbilityIcon(gem.Skill):UiArt.Circle,gem.HasSkill?AbilityColor(gem.Skill):Grey);
            }
            int charges=h.FlaskCharges[0];
            Tile(5,SkillSlot.R,Key(BindAction.Potion),$"Potion {charges}/3",UiArt.Flask,charges>0?Red:Grey);
            for(int i=0;i<3;i++) Diamond(806+i*14,647,5,i<charges?Red:Tint(Grey,.4f));
            if(LowLife)
            {
                Frame(486,531,308,38,Tint(ImpactCrimson,.35f),Red);
                Label(486,531,308,38,charges>0?$"LOW LIFE  •  [ {Key(BindAction.Potion)} ] DRINK POTION":"LOW LIFE  •  POTION EMPTY",17,White,Center,true);
            }
            float jolt=7*HurtFlashAlpha*Mathf.Sin((Time.time-hurtStart)*64);
            Orb(352+jolt,h.Life,d.Stats.MaxLife,Red,"LIFE",true);
            Orb(928,h.Mana,d.Stats.MaxMana,Blue,"MANA");
            if (d.Stats.MaxWard>0)
            {
                Fill(295,531,114,29,A(Ink,.91f));
                Fill(295,559,114*Mathf.Clamp01(h.Ward/d.Stats.MaxWard),2,Teal);
                Label(295,531,114,29,$"Ward  {h.Ward:0}",15,Teal,Center,true);
            }
            Fill(426,680,428,4,Tint(Gold));
            Fill(426,680,428*Mathf.Clamp01(d.ExperienceFraction),4,Gold);
            Label(425,684,430,20,h.Level>=GameLimits.MaxLevel?$"Lv {h.Level}    •    MAX":$"Lv {h.Level}    •    {d.ExperienceFraction*100:0}% XP",14,White);
            if(d.Layout?.IsHarvest==true)
            {
                int cap=h.BagCapacity();
                Fill(21,619,245,85,A(Ink,.92f));
                Fill(1014,619,245,85,A(Ink,.92f));
                Label(31,624,221,25,$"{Key(BindAction.Inventory)}    Gear   {h.Inventory.Count}/{cap}      Junk   {h.JunkCount}/{cap}",15,
                    h.Inventory.Count>=cap || h.JunkCount>=cap?Ember:White,Left,true);
                Label(31,649,221,25,$"{Key(BindAction.LootFilter)}    Loot filter   /   "+h.LootFilter.ToString().Replace("Plus","+"),15,Gold,Left);
                Label(31,674,221,25,$"{Key(BindAction.Tonic)}    Tonic   {h.Tonics}      {Key(BindAction.Elixir)}    Elixir   {h.Elixirs}",15,Grey,Left);
                Label(1027,624,222,25,$"{Key(BindAction.Character)}   Character      {Key(BindAction.Abilities)}   Abilities",15,White,Right);
                Label(1027,649,222,25,$"{Key(BindAction.Workshop)}   Workshop      {Key(BindAction.Journal)}   Journal",15,Gold,Right);
                Label(1027,674,222,25,"Esc   Pause      F1   Options",15,Grey,Right);
                return;
            }
            Fill(12,650,255,58,A(Ink,.76f));
            Fill(1013,650,255,58,A(Ink,.76f));
            Label(22,653,236,25,$"{Key(BindAction.LootFilter)}    Loot    /    "+h.LootFilter.ToString().Replace("Plus","+"),15,Gold,Left);
            Label(22,679,239,25,$"{Key(BindAction.Inventory)}    Gear       {Key(BindAction.Abilities)}    Abilities",15,White,Left);
            string shortcuts = d.Layout?.IsHarvest == true ? $"{Key(BindAction.Character)}    Passives"
                : $"{Key(BindAction.Character)}    Passives       {Key(BindAction.Workshop)}    " + (d.Layout?.IsVault == true ? "Bingo" : "Altar");
            Label(1021,653,236,25,shortcuts,15,White,Right);
            Label(1021,679,236,25,"Esc    Menu       F1    Options",15,Grey,Right);
        }

        void Orb(float cx,float value,float max,Color color,string name,bool life=false)
        {
            float f=Mathf.Clamp01(value/Mathf.Max(1,max));
            Dot(cx,634,140,Border); Dot(cx,634,134,Ink);
            Image(art.Ring,cx-65,569,130,130,life && LowLife?Red:Gold);
            if(life && LowLife) Image(art.Ring,cx-72,562,144,144,ImpactCrimson);
            Dot(cx,634,122,Tint(color,.13f));
            if(life && GhostLife>value)
            {
                float ghost=Mathf.Clamp01(GhostLife/Mathf.Max(1,max));
                GUI.color=A(White,.8f);
                GUI.DrawTextureWithTexCoords(new Rect(cx-61,695-122*ghost,122,122*ghost),art.Disc,new Rect(0,0,1,ghost));
                GUI.color=Color.white;
            }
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
            int maxShown = Mathf.Max(1, Mathf.RoundToInt(max));
            int valShown = value <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(value - .05f), 1, value <= max + .01f ? maxShown : Mathf.RoundToInt(value));
            Label(cx-56,620,112,32,$"{valShown}",26,White,Center,true);
            Label(cx-56,650,112,21,$"/ {maxShown}",15,White);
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
            plates.Add(new Rect(0,0,338,d.Layout?.IsVault==true?260:194));
            plates.Add(new Rect(1000,0,280,d.Layout?.IsHarvest==true?301:230));
            plates.Add(new Rect(330,0,620,182));
            plates.Add(new Rect(610,330,60,60));
            plates.Add(new Rect(440,470,400,52));
            if(d.Vault.PlunderFeed.Count>0) plates.Add(new Rect(21,410,248,150));
            plates.Add(new Rect(277,531,730,189));
            int limit=plates.Count+12;
            foreach(var m in d.Markers)
            {
                // Avoid spoilers through walls. The active prompt uses a real
                // line-of-sight test while overhead markers identify actual drops.
                if (d.Layout?.IsHarvest==true && m.Symbol is not (MapSymbol.Loot or MapSymbol.Exit)) continue;
                if (string.IsNullOrEmpty(m.Label) || (m.Position-d.Camera.transform.position).sqrMagnitude>225 ||
                    !Project(m.Position,out var p)) continue;
                Rect rect=new(p.x-101,p.y-12,202,24);
                for(int i=0;i<plates.Count;i++)
                    if (rect.Overlaps(plates[i])) { rect.y-=26; i=-1; }
                if (rect.x<0 || rect.xMax>1280 || rect.y<20 || rect.y>552) continue;
                plates.Add(rect);
                Fill(rect.x,rect.y,202,24,A(Ink,.84f));
                Label(rect.x+3,rect.y,196,24,m.Label,15,m.Symbol==MapSymbol.Loot?Rarities[(int)m.Rarity]:White);
                if (plates.Count>=limit) break;
            }
            for(int i=numbers.Count-1;i>=0;i--)
            {
                var (e,start,offset)=numbers[i];
                float age=Time.time-start;
                if (age>1.1f) { numbers.RemoveAt(i); continue; }
                Vector2 p=new(640,449);
                if (!e.OnPlayer && !Project(e.Position+Vector3.up*(.35f+age),out p)) continue;
                p.x+=(offset-2)*27;
                p.y-=age*50+offset%2*19;
                Color color=e.Healing?Teal:e.OnPlayer?Red:e.Critical?Gold:Elements[(int)e.Element];
                string amount=(e.Healing?"+":e.OnPlayer?"-":"")+Mathf.CeilToInt(e.Amount)+(e.Critical?"!":"");
                if (e.Ailment.HasValue) amount+="  "+e.Ailment;
                plates.Add(new Rect(p.x-64,p.y-21,128,42));
                Label(p.x-104,p.y-21,208,42,amount,e.Critical?28:20,A(color,Mathf.Clamp01((1.1f-age)*4)),Center,true);
            }
        }

    }
}
