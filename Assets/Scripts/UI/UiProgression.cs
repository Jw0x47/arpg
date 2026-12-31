using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        int skillIndex=(int)SkillSlot.Q,nodeId=-1;
        Vector2 pan;
        float zoom=1;
        bool dragging;
        readonly Dictionary<int, Vector2> points=new();

        static readonly SkillSlot[] AbilitySlots={SkillSlot.Q,SkillSlot.E,SkillSlot.F};
        public void SelectSkill(int slot) => skillIndex=VaultAbilityCatalog.IsAbilitySlot((SkillSlot)slot)?slot:(int)SkillSlot.Q;
        public void SelectNode(int id) => nodeId=id;

        WeaponType Weapon => d.Hero.Equipment[(int)Slot.MainHand]?.Weapon ?? WeaponType.None;
        string AttackName => VaultAbilityCatalog.WeaponAttack(Weapon) switch
        {
            SkillId.PhantomArrow=>"Arrow", SkillId.GlacialSpike=>"Arcane bolt", _=>"Cleave"
        };
        static string AbilityIcon(SkillId skill) =>
            skill==SkillId.SpectralThrow?UiArt.Arrow:UiArt.Skills[(int)skill];

        static Color AbilityColor(SkillId skill) => skill switch
        {
            SkillId.LeapSlam=>Gold, SkillId.Fireball=>Ember, SkillId.FrostNova=>Blue,
            SkillId.SpectralThrow=>Teal, SkillId.ChainLightning=>Hex(0xb4d8ff), _=>Elements[4]
        };

        void Abilities()
        {
            Header("Vault Abilities");
            bool bow=Weapon==WeaponType.Bow;
            void WeaponSlot(int x,string key,string name,string icon,string detail)
            {
                Frame(x,108,200,104,Ink,Border);
                Icon(icon,x+12,124,39,Grey);
                Label(x+63,117,125,22,key,15,Gold,Left,true);
                Label(x+63,139,125,26,name,18,White,Left,true);
                Label(x+12,172,176,28,detail,15,Grey,Left);
            }
            WeaponSlot(59,"LMB",AttackName,UiArt.Gear(Slot.MainHand,Weapon),(Weapon==WeaponType.None?"Unarmed":Words(Weapon))+"   /   0 mana");
            WeaponSlot(269,"RMB  /  C",bow?"Power shot":"Guard",bow?UiArt.Arrow:UiArt.Shield,
                bow?"Hold to zoom and draw":"Parry in the first 0.22s");
            for(int i=0;i<AbilitySlots.Length;i++)
            {
                int x=479+i*250,slot=(int)AbilitySlots[i];
                var link=d.Hero.SkillBar[slot];
                var ability=link.HasSkill?VaultAbilityCatalog.Get(link.Skill):null;
                bool active=skillIndex==slot;
                Frame(x,108,240,104,active?Tint(Gold,.16f):Ink,active?Gold:Over(x,108,240,104)?Teal:Border);
                if(active) Fill(x,108,240,3,Gold);
                Label(x+16,116,48,22,AbilitySlots[i].ToString(),16,Gold,Left,true);
                if(ability!=null)
                {
                    var c=AbilityColor(ability.Skill);
                    Icon(AbilityIcon(ability.Skill),x+12,145,47,c);
                    Label(x+69,131,162,32,ability.Name,18,White,Left,true);
                    Label(x+69,164,162,26,link.Supports.Contains(ability.AugmentB)?ability.NameB:ability.NameA,16,c,Left);
                }
                else Label(x,139,240,40,"Choose an ability",16,Grey);
                if(Click(x,108,240,104)) SelectSkill(slot);
            }

            var selected=(SkillSlot)skillIndex;
            var current=d.Hero.SkillBar[skillIndex];
            Section(59,224,1160,$"SELECT Q, E OR F ABOVE     /     CHOOSE AN AUGMENT BELOW TO EQUIP ON    [ {selected} ]");
            for(int i=0;i<VaultAbilityCatalog.All.Count;i++)
            {
                var a=VaultAbilityCatalog.All[i];
                int x=59+i%3*390,y=266+i/3*205;
                var c=AbilityColor(a.Skill);
                bool active=current.HasSkill && current.Skill==a.Skill;
                Frame(x,y,379,192,Tint(c,active?.15f:.06f),active?Gold:Border);
                Image(art.Haze,x-5,y-6,90,90,A(c,.54f));
                Icon(AbilityIcon(a.Skill),x+16,y+18,47,c);
                Label(x+77,y+7,286,29,a.Name,20,c,Left,true);
                Label(x+77,y+36,286,42,a.Summary,15,White,Left,false,true);
                void Augment(int left,SupportGemId id,string title,string description)
                {
                    bool equipped=active && current.Supports.Contains(id);
                    bool hover=Over(left,y+88,174,91);
                    Frame(left,y+88,174,91,equipped?Tint(Gold,.23f):hover?Tint(c,.27f):Ink,equipped?Gold:hover?c:Tint(Grey,.4f));
                    if(equipped) Fill(left,y+88,174,3,Gold);
                    Label(left+4,y+94,166,27,title,16,equipped?Gold:White,Center,true);
                    Label(left+8,y+121,158,52,description,14,equipped?White:Grey,Center,false,true);
                    if(Click(left,y+88,174,91)) actions.Vault.EquipAbility?.Invoke(selected,a.Skill,id);
                }
                Augment(x+11,a.AugmentA,a.NameA,a.SummaryA);
                Augment(x+194,a.AugmentB,a.NameB,a.SummaryB);
            }
        }

        void ResetView() { pan=Vector2.zero; zoom=1; dragging=false; }

        static readonly Rect PassiveView=new(59,109,798,554);
        UiCanvasBuffer passiveLinks;
        Texture2D linkTexture;
        readonly List<(Vector2 a,Vector2 b,bool active)> cachedLinks=new();
        readonly List<(Vector2 a,Vector2 b,bool active)> links=new();

        void ProjectNodes(Dictionary<int,Vector2> positions,List<(Vector2 a,Vector2 b,bool active)> edges)
        {
            float extent=.001f;
            foreach(var node in d.Nodes) extent=Mathf.Max(extent,node.Position.magnitude);
            positions.Clear();
            edges.Clear();
            Vector2 center=PassiveView.size*.5f+pan;
            foreach(var node in d.Nodes)
                positions[node.Id]=center+new Vector2(node.Position.x,-node.Position.y)*(243*zoom/extent);
            foreach(var node in d.Nodes)
                foreach(int neighbor in node.Neighbors)
                    if(positions.TryGetValue(neighbor,out var q))
                        edges.Add((positions[node.Id],q,node.Allocated));
        }

        static void RasterLinks(UiCanvasBuffer buffer,List<(Vector2 a,Vector2 b,bool active)> edges)
        {
            buffer.Clear();
            // Allocated strokes go last so reciprocal unallocated edges cannot obscure them.
            for(int pass=0;pass<2;pass++)
                foreach(var (a,b,active) in edges)
                    if(active==(pass==1))
                        buffer.Stroke(a,b,active?3:1.5f,active?Gold:Tint(Grey,.57f));
        }

        void DrawLinks()
        {
            if(!Painting) return;
            // Exact projected endpoints capture pan, zoom and graph changes as well as allocation.
            bool dirty=!linkTexture || links.Count!=cachedLinks.Count;
            for(int i=0;!dirty && i<links.Count;i++) dirty=!links[i].Equals(cachedLinks[i]);
            if(dirty)
            {
                passiveLinks ??= new UiCanvasBuffer(798,554);
                RasterLinks(passiveLinks,links);
                linkTexture=passiveLinks.Upload();
                cachedLinks.Clear();
                cachedLinks.AddRange(links);
            }
            Image(linkTexture,0,0,PassiveView.width,PassiveView.height,Color.white);
        }

        // Headless QA uses a separate CPU buffer and never changes the current view or cache.
        public bool PassiveLinkBoundsCheck(int width,int height)
        {
            if(width<=0 || height<=0 || d?.Nodes==null) return false;
            var edges=new List<(Vector2 a,Vector2 b,bool active)>();
            ProjectNodes(new(),edges);
            using var buffer=new UiCanvasBuffer(798,554);
            RasterLinks(buffer,edges);
            var screen=ScreenMatrix(width,height);
            var local=screen*Matrix4x4.Translate(PassiveView.position);
            bool visible=false;
            foreach(var (a,b,_) in edges)
            {
                for(int i=0;i<=8;i++)
                {
                    Vector2 p=Vector2.Lerp(a,b,i/8f);
                    Vector2 pixel=local.MultiplyPoint3x4(p);
                    if(Vector2.Distance(pixel,screen.MultiplyPoint3x4(PassiveView.position+p))>.01f) return false;
                    if(!PassiveView.Contains(PassiveView.position+p)) continue;
                    if(pixel.x<0 || pixel.y<0 || pixel.x>=width || pixel.y>=height ||
                       buffer.Pixel((int)p.x,(int)p.y).a==0) return false;
                    visible=true;
                }
            }
            return visible;
        }

        void Passives()
        {
            Header("Passive constellation");
            const int w=798,h=554;
            var e=Event.current;
            var view=PassiveView;
            if(view.Contains(e.mousePosition))
            {
                if(e.type==EventType.ScrollWheel)
                {
                    float before=zoom;
                    zoom=Mathf.Clamp(zoom*Mathf.Pow(1.1f,-e.delta.y),.7f,2.8f);
                    pan+=(e.mousePosition-view.center-pan)*(1-zoom/before);
                    e.Use();
                }
                if(e.type==EventType.MouseDown && e.button==0) dragging=true;
            }
            if(e.rawType==EventType.MouseUp) dragging=false;
            if(dragging && e.type==EventType.MouseDrag) { pan+=e.delta; e.Use(); }
            pan=Vector2.ClampMagnitude(pan,245*zoom);
            Frame(view.x,view.y,w,h,Ink,Border);
            UiNode selected;
            BeginGroup(view);
            try { DrawConstellation(e,out selected); }
            finally { EndGroup(); }

            Section(884,115,333,$"PASSIVE POINTS     /     {d.Hero.PassivePoints}");
            if(selected!=null)
            {
                var n=selected;
                var c=n.Keystone.HasValue?Ember:Teal;
                Seal(1050,236,60,n.Keystone.HasValue?UiArt.Skills[(int)n.Keystone.Value*3]:UiArt.Crystal,c);
                Label(885,315,330,28,n.Keystone.HasValue?"K E Y S T O N E":"P A S S I V E",15,c);
                Label(885,346,330,41,n.Name,24,White,Center,true);
                Label(891,391,318,97,n.Description,17,Grey,Center,false,true);
                if(Button(884,497,333,49,n.Allocated?"Allocated":n.Available?"Allocate point":"Unavailable",
                    true,!n.Allocated && n.Available)) actions.Allocate?.Invoke(n.Id);
            }
            Label(884,563,333,33,"Drag to pan   /   Scroll to zoom",16,Grey);
            if(Button(884,606,333,41,"Reset view")) ResetView();
        }

        void DrawConstellation(Event e,out UiNode selected)
        {
            const int w=798,h=554;
            const float cx=w/2f,cy=h/2f;
            var center=new Vector2(cx,cy)+pan;
            Image(art.Haze,center.x-415,center.y-415,830,830,Tint(Blue,.30f));
            for(int i=0;i<90;i++)
                Dot(i*271%w,i*173%h,i%4==0?2:1,A(Grey,.43f));
            ProjectNodes(points,links);
            DrawLinks();
            selected=null;
            foreach(var node in d.Nodes)
                if(node.Id==nodeId || selected==null || (node.Keystone.HasValue && nodeId<0 && selected.Keystone==null))
                    selected=node;
            Seal(center.x,center.y,25*zoom,UiArt.Flame,Gold);
            foreach(var node in d.Nodes)
            {
                Vector2 p=points[node.Id];
                bool key=node.Keystone.HasValue;
                float r=(key?21:12)*Mathf.Sqrt(zoom);
                bool hover=new Rect(0,0,w,h).Contains(e.mousePosition) && Vector2.Distance(e.mousePosition,p)<r;
                if(hover && e.type==EventType.MouseDown && e.button==0)
                { selected=node; SelectNode(node.Id); dragging=false; e.Use(); }
                Color c=node.Allocated?Gold:node.Available?Teal:key?Ember:Grey;
                if(key || node.Allocated) Image(art.Haze,p.x-2*r,p.y-2*r,4*r,4*r,A(c,.65f));
                if(selected==node||hover) Image(art.Ring,p.x-r-5,p.y-r-5,2*r+10,2*r+10,White);
                if(key) Diamond(p.x,p.y,r*1.2f,c);
                Dot(p.x,p.y,2*r,c);
                Dot(p.x,p.y,2*r-4,Tint(c,node.Allocated?.44f:.10f));
                if(key) Icon(UiArt.Skills[(int)node.Keystone.Value*3],p.x-r*.7f,p.y-r*.7f,r*1.4f,c);
                else Diamond(p.x,p.y,r*.43f,c);
            }
        }

        static readonly Color[] BiomeColors={Teal,Blue,Ember,Hex(0xb7de74),Hex(0xc3abff)};
        static readonly string[] ObjectiveHints={
            "Light the scattered monoliths.", "Hold within 9 m for 8s or defeat the defenders.",
            "Collect elixir and touch the purple lodestone.", "Bring four kinds of relics to the altar.",
            "Defeat the Guardian to unlock the hoard."
        };

        void VaultAltar()
        {
            if(d.Layout?.IsVault==true) { Bingo(); return; }
            Header("Vault Altar");
            var hero=d.Hero;
            int theme=hero.SelectedVaultTheme,objective=hero.SelectedVaultObjective;
            Section(59,110,560,"CRYSTAL   /   BIOME");
            Section(659,110,560,"CRYSTAL   /   OBJECTIVE");
            for(int i=-1;i<BiomeColors.Length;i++)
            {
                int y=155+(i+1)*64;
                var c=i<0?Gold:BiomeColors[i];
                if(Button(59,y,560,55,"",theme==i))
                    actions.Vault.SelectCrystal?.Invoke(i,objective);
                Icon(i<0?UiArt.Star:UiArt.Crystal,78,y+10,35,c);
                Label(133,y,464,55,i<0?"Random biome":Words((VaultTheme)i),19,c,Left,true);
                if(Button(659,y,560,55,"",objective==i))
                    actions.Vault.SelectCrystal?.Invoke(theme,i);
                Label(677,y+3,526,24,i<0?"Random objective":Words((VaultObjectiveKind)i),17,objective==i?Gold:White,Left,true);
                Label(677,y+27,526,23,i<0?"Roll a new objective on entry.":ObjectiveHints[i],15,Grey,Left);
            }
            Fill(59,553,1160,1,Border);
            Label(59,577,692,33,"Extract for 50% bonus plunder XP.",20,Gold,Left,true);
            Label(59,613,692,36,"Finish the objective for a crate. Bingo lines upgrade its tier.",17,White,Left);
            if(Button(781,579,438,69,$"Enter Vault     /     Level {hero.Level}",true)) actions.OpenVault?.Invoke();
        }
    }
}
