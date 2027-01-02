using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        UiCanvasBuffer MiniFloors,LargeMapBuffer;
        DungeonLayoutData cachedMapLayout;
        int cachedMapSeed;
        readonly List<List<Rect>> cachedRoomFootprints=new();
        static readonly Rect MiniView=new(1057,23,201,177), FullView=new(354,34,890,450);
        static readonly Color Crimson=Hex(0xff4271);
        static readonly string[] Cardinals={"N","E","S","W"};

        readonly struct MapProjection
        {
            public readonly Rect View;
            public readonly Vector3 Eye,Origin;
            public readonly float Scale,Yaw;
            public readonly Vector2 Forward;
            readonly float cos,sin;

            public MapProjection(Transform camera,DungeonLayoutData layout,bool large)
            {
                View=large?FullView:MiniView;
                Eye=Origin=camera.position;
                Scale=layout?.IsVault==true?2.1f:3.35f;
                if(large && layout?.Rooms.Count>0)
                {
                    Bounds bounds=new(Eye,Vector3.one);
                    foreach(var room in layout.Rooms) bounds.Encapsulate(new Bounds(room.Center,room.Size));
                    Origin=bounds.center;
                    Scale=Mathf.Min((View.width-68)/bounds.size.x,(View.height-68)/bounds.size.z);
                }
                float heading=camera.eulerAngles.y*Mathf.Deg2Rad;
                Yaw=large?0:heading;
                cos=Mathf.Cos(Yaw);
                sin=Mathf.Sin(Yaw);
                Forward=new Vector2(Mathf.Sin(heading-Yaw),-Mathf.Cos(heading-Yaw));
            }

            public Vector2 At(Vector3 world)
            {
                Vector3 p=(world-Origin)*Scale;
                return View.size*.5f+new Vector2(p.x*cos-p.z*sin,-p.z*cos-p.x*sin);
            }
        }

        static Color TierColor(RoomData room) => room.Tier switch
        {
            VaultRoomTier.Entry=>Teal, VaultRoomTier.Challenge=>Crimson,
            VaultRoomTier.Boss=>Ember, VaultRoomTier.Omega=>Gold,
            _=>room.Type==RoomType.Boss?Ember:Grey
        };

        // Vertically stacked objects often share a map pixel. Keep the player clear
        // and stagger nearby glyphs by one diameter before hiding crowded labels.
        readonly List<Vector2> markerCenters=new();
        static bool PlaceMarker(List<Vector2> used,Vector2 size,ref Vector2 point)
        {
            if(point.x<0 || point.y<0 || point.x>=size.x || point.y>=size.y) return false;
            for(int i=0;i<5;i++)
            {
                Vector2 p=point+(i switch
                {
                    1=>Vector2.up*12, 2=>Vector2.down*12, 3=>Vector2.right*12, 4=>Vector2.left*12, _=>Vector2.zero
                });
                if(p.x<6 || p.y<6 || p.x>size.x-6 || p.y>size.y-6) continue;
                bool free=true;
                foreach(var other in used)
                    if((other-p).sqrMagnitude<121) { free=false; break; }
                if(!free) continue;
                used.Add(p);
                point=p;
                return true;
            }
            return false;
        }

        void EnsureRoomFootprints(DungeonLayoutData layout)
        {
            if(layout==null || !layout.IsVault) return;
            if(ReferenceEquals(cachedMapLayout,layout) && cachedMapSeed==layout.Seed && cachedRoomFootprints.Count==layout.Rooms.Count) return;
            cachedRoomFootprints.Clear();
            foreach(var room in layout.Rooms)
                cachedRoomFootprints.Add(new List<Rect>(new VaultRoomCatalog(room).BuildingFootprints));
            cachedMapLayout=layout;
            cachedMapSeed=layout.Seed;
        }

        void RasterMap(UiCanvasBuffer buffer,MapProjection map,bool large,List<Vector2> used)
        {
            buffer.Clear();
            var layout=d.Layout;
            if(layout?.IsHarvest==true && geoMap!=null && !large)
            {
                int w=(int)map.View.width,h=(int)map.View.height;
                float cos=Mathf.Cos(map.Yaw),sin=Mathf.Sin(map.Yaw);
                for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    float dx=(x+.5f-w*.5f)/map.Scale;
                    float dy=(y+.5f-h*.5f)/map.Scale;
                    float wx=map.Origin.x+dx*cos-dy*sin;
                    float wz=map.Origin.z-dy*cos-dx*sin;
                    buffer.SetPixel(x,y,geoMap.SampleColor(wx,wz));
                }
            }
            else if(layout!=null)
            {
                EnsureRoomFootprints(layout);
                foreach(var link in layout.Connections)
                {
                    Vector2 a=map.At(link.Start),b=map.At(link.End),v=b-a;
                    Color c=link.Type==ConnectionType.Stairs?Gold:Grey;
                    float halfW=layout.IsVault && link.Type==ConnectionType.Passage
                        ? Mathf.Max(4,map.Scale*11)
                        : Mathf.Max(2,map.Scale*2);
                    buffer.Box((a+b)*.5f,new Vector2(v.magnitude*.5f+1,halfW),
                        Mathf.Atan2(v.y,v.x),Tint(c,.4f),c,1);
                }
                for(int r=0;r<layout.Rooms.Count;r++)
                {
                    var room=layout.Rooms[r];
                    Color c=layout.IsHarvest?Banner(City(r)):TierColor(room);
                    var half=new Vector2(room.Size.x,room.Size.z)*(.5f*map.Scale);
                    buffer.Box(map.At(room.Center),half,-map.Yaw,A(Tint(c,.25f),.9f),c,large?2:1.35f);
                    if(!layout.IsVault || r>=cachedRoomFootprints.Count) continue;
                    foreach(var fp in cachedRoomFootprints[r])
                    {
                        var local=new Vector3(fp.center.x,0,fp.center.y);
                        var bHalf=fp.size*(.5f*map.Scale);
                        buffer.Box(map.At(room.Center+local),bHalf,-map.Yaw,A(Tint(c,.55f),.95f),White,large?1.2f:1f);
                    }
                }
            }
            used.Clear();
            used.Add(map.At(map.Eye));
            if(d.Vault.HunterSeconds>0 && layout?.IsVault==true)
                foreach(var beacon in d.Vault.Beacons)
                {
                    Vector2 p=map.At(beacon.Position);
                    if(PlaceMarker(used,map.View.size,ref p))
                        buffer.Elevation(p,beacon.Position.y-map.Eye.y,5,BeaconColor(beacon));
                }
            foreach(var m in d.Markers)
            {
                Vector2 p=map.At(m.Position);
                if(m.Symbol==MapSymbol.Loot && m.Rarity<Rarity.Legendary) continue;
                if(layout?.IsHarvest==true)
                {
                    if(!IsMapRevealed(m.Position)) continue;
                    if(m.Symbol==MapSymbol.Chest && (m.Position-map.Eye).sqrMagnitude>100) continue;
                }
                if(!PlaceMarker(used,map.View.size,ref p)) continue;
                Color color=m.Symbol switch
                {
                    MapSymbol.Enemy=>Red, MapSymbol.Boss=>Ember, MapSymbol.Elite or MapSymbol.Chest=>Gold,
                    MapSymbol.Loot=>Rarities[(int)m.Rarity], MapSymbol.Exit or MapSymbol.Waypoint=>Teal,
                    MapSymbol.Shrine=>Blue, _=>White
                };
                if(m.Symbol==MapSymbol.Loot)
                {
                    for(int i=0;i<4;i++)
                    {
                        float a=i*Mathf.PI/4;
                        var ray=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(i%2==0?8:5);
                        buffer.Stroke(p-ray,p+ray,2,color);
                    }
                }
                else
                {
                    float r=m.Symbol==MapSymbol.Boss?7:m.Symbol==MapSymbol.Enemy?3.5f:5;
                    if(m.Symbol is MapSymbol.Chest or MapSymbol.Exit or MapSymbol.Waypoint or MapSymbol.Elite or MapSymbol.Boss)
                        buffer.Box(p,Vector2.one*(r+1),m.Symbol==MapSymbol.Chest?0:Mathf.PI/4,Ink,color,1);
                    buffer.Elevation(p,m.Position.y-map.Eye.y,r,color);
                }
            }

            Vector2 player=map.At(map.Eye),forward=map.Forward;
            Vector2 side=new(-forward.y*6,forward.x*6);
            for(int i=0;i<2;i++)
            {
                float weight=i==0?7:4;
                Color c=i==0?Ink:Teal;
                buffer.Stroke(player-forward*6-side,player+forward*9,weight,c);
                buffer.Stroke(player-forward*6+side,player+forward*9,weight,c);
            }
        }

        void Map(bool large)
        {
            var map=new MapProjection(d.Camera.transform,d.Layout,large);
            Rect view=map.View;
            int w=(int)view.width,h=(int)view.height;
            var buffer=large ? (LargeMapBuffer ??= new(w,h)) : (MiniFloors ??= new(w,h));
            RasterMap(buffer,map,large,markerCenters);
            Fill(view.x,view.y,w,h,A(Ink,large?.66f:.83f));
            BeginGroup(view);
            try
            {
                if(large)
                {
                    for(int x=w/2%32;x<w;x+=32) Fill(x,0,1,h,A(Teal,.06f));
                    for(int y=h/2%32;y<h;y+=32) Fill(0,y,w,1,A(Teal,.06f));
                }
                Image(buffer.Upload(),0,0,w,h,Color.white);
                if(!large && d.Layout?.IsHarvest==true && chart!=null)
                {
                    Vector2 arch=map.At(d.ReturnPoint);
                    if((arch-map.View.size*.5f).sqrMagnitude>196){
                        Dot(arch.x,arch.y,25,Ink);
                        Icon(ArchGlyph,arch.x-10,arch.y-10,20,Gold);
                    }
                    for(int k=1;k<d.ExtractionPoints.Count;k++)
                    {
                        if(!IsMapRevealed(d.ExtractionPoints[k])) continue;
                        Vector2 wp=map.At(d.ExtractionPoints[k]);
                        if((wp-map.View.size*.5f).sqrMagnitude>196 && wp.x>=4 && wp.x<=w-4 && wp.y>=4 && wp.y<=h-4)
                        {
                            Dot(wp.x,wp.y,22,Ink);
                            Icon(ArchGlyph,wp.x-9,wp.y-9,18,Teal);
                        }
                    }
                    if(d.Away && chart.Here!=chart.Home)
                    {
                        var near=NearestKnownExtraction(out _, out var path);
                        Vector2 at=map.At(path.Length>1?d.Layout.Rooms[path[1]].Center:near);
                        Dot(at.x,at.y,19,Ink);
                        Diamond(at.x,at.y,8,Gold);
                        Diamond(at.x,at.y,4,Ink);
                    }
                }
                // Keep labels upright as north rotates around the minimap.
                for(int i=0;i<4;i++)
                {
                    float a=i*Mathf.PI/2-map.Yaw;
                    Vector2 v=new(Mathf.Sin(a),-Mathf.Cos(a));
                    float t=1/Mathf.Max(Mathf.Abs(v.x)/(w/2f-13),Mathf.Abs(v.y)/(h/2f-12));
                    Vector2 p=view.size*.5f+v*t;
                    Color c=i==0?Gold:Grey;
                    Frame(p.x-10,p.y-10,20,20,Ink,c);
                    Label(p.x-10,p.y-10,20,20,Cardinals[i],14,c,Center,true);
                }
            }
            finally { EndGroup(); }
            Color edge=large?Teal:Gold;
            Fill(view.x,view.y,w,1,edge); Fill(view.x,view.yMax,w,1,edge);
            Fill(view.x,view.y,1,h,edge); Fill(view.xMax,view.y,1,h,edge);
            if(large)
            {
                Fill(view.x,view.yMax+1,w,38,A(Ink,.9f));
                if(d.Layout?.IsVault==true)
                {
                    string[] tiers={"Common","Challenge","Omega","Boss","Entry"};
                    Color[] colors={Grey,Crimson,Gold,Ember,Teal};
                    for(int i=0;i<tiers.Length;i++)
                        Label(view.x+i*108,view.yMax,108,38,tiers[i],15,colors[i],Center,true);
                    Label(view.x+540,view.yMax,345,38,"Triangle   Above / Below     •     Dot   Level",15,White);
                }
                else Label(view.x,view.yMax,w,38,"Teal   Portal / Exit     •     Red   Enemy     •     Gold   Elite / Chest     •     Star   Treasure",16,White);
            }
            else if(d.Layout?.IsHarvest==true)
            {
                Fill(view.x,view.yMax+1,w,25,A(Ink,.83f));
                Label(view.x+8,view.yMax+1,w-16,25,$"{Key(BindAction.Map)}   /   Wilderness map",14,Gold,Center,true);
            }
            else Label(view.x,view.yMax+2,w,25,$"{Key(BindAction.Map)}   /   Map",14,Gold,Right);
        }

        public bool MapProjectionCheck(int width,int height,bool large=true)
        {
            if(width<=0 || height<=0 || d?.Camera==null || d.Layout==null) return false;
            var map=new MapProjection(d.Camera.transform,d.Layout,large);
            Rect view=map.View;
            using var buffer=new UiCanvasBuffer((int)view.width,(int)view.height);
            RasterMap(buffer,map,large,new());
            var screen=ScreenMatrix(width,height);
            var local=screen*Matrix4x4.Translate(view.position);
            bool Inside(Vector2 p)
            {
                Vector2 pixel=local.MultiplyPoint3x4(p);
                return view.Contains(p+view.position) && pixel.x>=0 && pixel.y>=0 && pixel.x<width && pixel.y<height
                    && Vector2.Distance(pixel,screen.MultiplyPoint3x4(view.position+p))<.01f;
            }
            if(large)
            {
                foreach(var room in d.Layout.Rooms)
                {
                    var p=map.At(room.Center);
                    var half=new Vector2(room.Size.x,room.Size.z)*(map.Scale*.5f);
                    if(!Inside(p-half) || !Inside(p+half) || buffer.Pixel((int)p.x,(int)p.y).a==0) return false;
                }
            }
            else if(Vector2.Distance(map.At(map.Eye),view.size*.5f)>.01f) return false;
            foreach(int side in new[]{-1,1})
            {
                var p=map.At(map.Eye)+map.Forward*1.5f+new Vector2(-map.Forward.y,map.Forward.x)*(side*3);
                if(!Inside(p) || !buffer.Pixel((int)p.x,(int)p.y).Equals((Color32)Teal)) return false;
            }
            return true;
        }
    }
}
