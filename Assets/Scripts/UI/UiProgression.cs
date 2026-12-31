using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        int skillIndex,nodeId=-1,stone,tier=1;
        Vector2 pan;
        float zoom=1;
        bool dragging;
        readonly Dictionary<int, Vector2> points=new();

        public void SelectSkill(int slot) => skillIndex=Mathf.Clamp(slot,0,5);
        public void SelectNode(int id) => nodeId=id;

        void Gems()
        {
            Header("Skill gems");
            var h=d.Hero;
            Section(59,102,1161,"SKILL BAR     /     SELECT A SOCKET");
            for(int i=0;i<6;i++)
            {
                int x=59+i*195;
                var gem=h.SkillBar[i];
                bool active=skillIndex==i;
                var c=gem.HasSkill?Classes[(int)gem.Skill/6]:Grey;
                Frame(x,147,185,146,active?Tint(c,.16f):Ink,active?Gold:Over(x,147,185,146)?Teal:Border);
                if(active) Fill(x,147,185,3,Gold);
                Label(x+11,155,44,23,((SkillSlot)i).ToString(),15,Gold,Left,true);
                if(gem.HasSkill)
                {
                    Image(art.Haze,x+32,134,120,120,A(c,.48f));
                    Icon(UiArt.Skills[(int)gem.Skill],x+65,161,55,c);
                }
                else Icon(UiArt.Crystal,x+69,166,46,Tint(Grey,.42f));
                Label(x+4,222,177,26,gem.HasSkill?Words(gem.Skill):"Empty socket",17,gem.HasSkill?White:Grey,Center,true);
                Fill(x+58,268,68,2,Border);
                for(int j=0;j<3;j++)
                {
                    Diamond(x+58+j*34,269,12,j<gem.Supports.Count?Teal:Border);
                    Diamond(x+58+j*34,269,9,j<gem.Supports.Count?Tint(Teal,.54f):Ink);
                }
                if(Click(x,147,185,146)) SelectSkill(i);
            }
            var current=h.SkillBar[skillIndex];
            var slot=(SkillSlot)skillIndex;
            Section(59,310,568,"ACTIVE GEMS    /    CLICK TO SOCKET");
            Section(652,310,568,"SUPPORTS    /    CLICK TO LINK OR REMOVE");
            string hint="Unlearned gems   +   20 gold at the Gemcutter";
            for(int i=0;i<18;i++)
            {
                int x=59+i%3*192,y=355+i/3*46;
                var id=(SkillId)i;
                bool known=h.Skills.Contains(id), active=current.HasSkill && current.Skill==id;
                if(Button(x,y,184,40,"",active,known||actions.LearnSkill!=null))
                {
                    if(known) actions.Socket?.Invoke(slot,id);
                    else actions.LearnSkill?.Invoke(id);
                    return;
                }
                Icon(UiArt.Skills[i],x+7,y+6,28,known?Classes[i/6]:Grey);
                Label(x+40,y,139,40,(known?"":"+ ")+Words(id),15,known?White:Grey,Left);
                if(Over(x,y,184,40)) hint=known?"Socket "+Words(id)+" on "+slot:"Learn "+Words(id)+"   •   20 gold";
            }
            for(int i=0;i<12;i++)
            {
                int x=652+i%2*288,y=355+i/2*46;
                var id=(SupportGemId)i;
                bool known=h.Supports.Contains(id), linked=current.Supports.Contains(id);
                if(Button(x,y,280,40,"",linked,linked || (known?current.HasSkill:actions.LearnSupport!=null)))
                {
                    if(linked) actions.Unlink?.Invoke(slot,id);
                    else if(known) actions.Link?.Invoke(slot,id);
                    else actions.LearnSupport?.Invoke(id);
                    return;
                }
                Diamond(x+20,y+20,9,linked?Teal:known?Gold:Tint(Grey,.45f));
                if(!linked) Diamond(x+20,y+20,6,Ink);
                Label(x+40,y,234,40,(known||linked?"":"+ ")+Words(id),16,linked?Teal:known?White:Grey,Left);
                if(Over(x,y,280,40)) hint=(linked?"Unlink ":known?"Link ":"Learn for 20 gold   •   ")+Words(id);
            }
            Label(59,637,568,31,hint,16,Gold,Left);
            Label(652,637,568,31,$"{slot}   •   {current.Supports.Count} / 3 linked     •     {h.Gold} gold",16,Teal,Left);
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

        void Journal()
        {
            Header(Panel==PanelId.Waypoint?"Waypoint":"Quest journal");
            var hero=d.Hero;
            Section(61,112,549,"CURRENT OBJECTIVE");
            Label(61,154,549,46,d.AreaName??Words(hero.Act),24,White,Left,true);
            Label(61,204,549,70,d.Objective,19,Teal,TextAnchor.UpperLeft,false,true);
            Section(61,282,549,"COMPLETED QUESTS");
            var list=hero.CompletedQuests;
            page=Mathf.Clamp(page,0,Mathf.Max(0,(list.Count-1)/8));
            if(list.Count==0) Label(61,327,549,44,"No completed quests yet.",17,Grey,Left);
            for(int i=0;i<8 && page*8+i<list.Count;i++)
                Label(61,327+i*34,549,33,"•    "+Words(list[page*8+i]),18,White,Left);
            if(Button(61,617,260,39,"Previous",false,page>0)) page--;
            if(Button(350,617,260,39,"Next",false,(page+1)*8<list.Count)) page++;
            if (d.Layout?.IsVault == true)
            {
                Section(654,112,562,"VAULT EXTRACTION");
                Label(654,172,562,116,"Complete the objective for a crate. Return to the Entry Portal to extract. Leaving early forfeits the crate.",19,White,Left,false,true);
                if (Button(654,310,562,60,"B    View Vault Bingo",true)) Request(PanelId.Bingo);
                return;
            }
            Section(654,112,562,"WAYPOINT TRAVEL");
            for(int i=0;i<4;i++)
            {
                var act=(ActId)i;
                bool open=i==0||hero.Waypoints.Contains(act);
                if(Button(654,171+i*96,562,77,(i==0?"Emberhold Sanctuary":$"Act {i}     /     {Words(act)}")+
                    (open?"":"     •     Locked"),hero.Act==act,open)) actions.Travel?.Invoke(act);
            }
            if (hero.Act == ActId.Sanctuary)
            {
                if (Button(654,561,562,64,$"Enter Vault    /    Level {hero.Level}    /    Free",true)) actions.OpenVault?.Invoke();
            }
            else Label(654,575,562,52,"Use the Astral Map Device in Emberhold to open a Rift.",16,Gold);
        }

        void MapDevice()
        {
            Header("Astral Map Device");
            var stones=d.Hero.Waystones;
            Section(60,110,556,$"WAYSTONES   /   {stones.Count}");
            page=Mathf.Clamp(page,0,Mathf.Max(0,(stones.Count-1)/8));
            stone=Mathf.Clamp(stone,0,Mathf.Max(0,stones.Count-1));
            for(int i=0;i<8 && page*8+i<stones.Count;i++)
            {
                int j=page*8+i;
                var s=stones[j];
                if(Button(60,164+i*56,556,48,$"Tier {s.Tier}     /     {s.Modifiers.Count} modifiers     /     +{s.ItemQuantityPercent:0}% quantity",j==stone))
                    stone=j;
            }
            if(Button(60,625,268,38,"Previous",false,page>0)) stone=--page*8;
            if(Button(348,625,268,38,"Next",false,(page+1)*8<stones.Count)) stone=++page*8;
            Seal(927,170,48,UiArt.Crystal,Teal);
            Section(679,467,500,"CRAFT WAYSTONE");
            if(Button(679,512,54,38,"-",false,tier>1)) tier--;
            if(Button(1125,512,54,38,"+",false,tier<GameLimits.MaxTier)) tier++;
            Label(733,512,392,38,$"Tier {tier}    •    {tier*3} scrap    {tier} dust    {tier-1} crystals",16,White);
            if(Button(679,566,500,44,"Craft tier "+tier,true)) actions.CraftWaystone?.Invoke(tier);
            Label(679,619,500,42,$"Scrap  {d.Hero.Scrap}     Dust  {d.Hero.ArcaneDust}     Crystals  {d.Hero.VeiledCrystals}",16,Gold);
            if(stones.Count==0)
            {
                Label(640,326,558,42,"No waystones available",22,Grey);
                return;
            }
            var selected=stones[stone];
            Label(640,223,558,44,"Astral Rift    /    Tier "+selected.Tier,24,Gold);
            Label(640,267,558,35,$"+{selected.ItemQuantityPercent:0}% quantity    •    +{selected.ItemRarityPercent:0}% rarity",17,White);
            string text="";
            foreach(var mod in selected.Modifiers) text+=(text==""?"":"    •    ")+Words(mod);
            Label(680,302,490,83,text,17,Ember,Center,false,true);
            if(Button(679,394,242,51,"Reroll   •   1 Chaos")) actions.RerollWaystone?.Invoke(stone);
            if(Button(937,394,242,51,"Open Rift",true)) actions.OpenRift?.Invoke(stone);
        }
    }
}
