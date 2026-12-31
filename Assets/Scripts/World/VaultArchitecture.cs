using Ashenfall.Core;
using UnityEngine;
using static Ashenfall.World.Finish;
using static Ashenfall.Core.VaultRoomTemplate;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    internal sealed partial class Architecture
    {
        static Finish Accent(RoomData room) => room.Tier switch
        {
            VaultRoomTier.Entry => Cyan, VaultRoomTier.Boss => Flame,
            VaultRoomTier.Omega => Yellow, VaultRoomTier.Challenge => Crimson, _ => Rune
        };

        static void Block(Stonework s, Vector3 center, Vector3 size, Finish finish)
        {
            s.Solid(center,size);
            s.Box(center,size,finish);
        }

        void VaultRoom(int index)
        {
            var room = map.Rooms[index];
            var s = Batch($"{room.Tier} • {room.Template}",room.Center);
            var trim = Accent(room);
            bool canopy = room.Template == LivingCanopyOmega;
            void Deck(float x, float y, float z, float width, float depth, Finish surface)
            {
                var p = new Vector3(x,y,z);
                s.Solid(p+down*.3f,new Vector3(width,.6f,depth));
                s.Box(p+down*.4f,new Vector3(width,.4f,depth),canopy ? Wood : Basalt);
                s.Box(p+down*.2f,new Vector3(width+.02f,.06f,depth+.02f),Bronze);
                int nx = Mathf.CeilToInt(width/3), nz = Mathf.CeilToInt(depth/3);
                for (int a = 0; a < nx; a++)
                for (int b = 0; b < nz; b++)
                {
                    var tile = p + new Vector3(width*((a+.5f)/nx-.5f),-.1f,depth*((b+.5f)/nz-.5f));
                    s.Box(tile,new Vector3(width/nx-.022f,.2f,depth/nz-.022f),
                        !canopy && rng.Chance(.25f) ? Stone : surface);
                }
            }

            var chamber = map.DungeonDoors.Find(d => d.RoomIndex == index);
            var plan = new VaultRoomCatalog(room,chamber);
            foreach (var deck in plan.Decks)
            {
                var p = deck.Center;
                float depth = deck.North-deck.South;
                if (deck.Ramp)
                    Stair(s,new Vector3(p.x,deck.Floor,deck.South),deck.Rise,depth,trim);
                else
                {
                    var surface = deck.Floor switch
                    {
                        -6 when room.Template == SunkenCistern => Pool,
                        -6 when room.Template == ForgeFoundry => Coal,
                        0 => Paver, 13 => canopy ? Oak : Wood, _ => Wall
                    };
                    Deck(p.x,p.y,p.z,deck.Right-deck.Left,depth,surface);
                }
            }
            foreach (var wall in plan.Walls)
            {
                if (wall.min.y > 0) s.Solid(wall.center,wall.size); // sculpted sky-forge anvil
                else Facade(s,room,wall);
            }
            Block(s,up*18.5f,new Vector3(40,1,40),Basalt);
            for (int k = 0; k < 4; k++)
            {
                var q = Quaternion.Euler(0,k*90,0);

                s.Box(q*new Vector3(0,17.6f,12),new Vector3(40,.8f,.8f),Wood,k*90);
                s.Box(q*new Vector3(0,17.16f,12),new Vector3(40,.1f,.14f),trim,k*90);
                var link = map.Connections.Find(c => (c.From == index && Dot(c.Start-room.Center,q*forward)>19) ||
                    (c.To == index && Dot(c.End-room.Center,q*forward)>19));
                bool open = (room.CompassExits & (CompassDirection)(1<<k)) != 0;
                var destination = open ? map.Rooms[link.From == index ? link.To : link.From] : null;
                var door = k == 0 ? map.DungeonDoors.Find(d => d.RoomIndex == index) : null;
                Boundary(s,k,room,destination,door);
            }
            Landmark(s,room);
            s.FinishMesh();
        }

        static void Stair(Stonework s, Vector3 start, float rise, float run, Finish trim)
        {
            float pitch = -Mathf.Atan2(rise,run)*Mathf.Rad2Deg;
            float length = Mathf.Sqrt(run*run+rise*rise);
            var q = Quaternion.Euler(pitch,0,0);
            var middle = start + q*forward*(length/2);
            s.Solid(middle + q*down*.22f,new Vector3(4,.44f,length),pitch);
            s.Box(middle + q*down*.4f,new Vector3(4,.4f,length),Basalt,pitch:pitch);
            for (int i = 0; i < 26; ++i)
            {
                var p = start + q*forward*(length*(i+.5f)/26);
                s.Box(p+down*.19f,new Vector3(4,.38f,run/26),i%2 == 0 ? Stone : Ash);
                s.Box(p+back*.17f,new Vector3(4,.02f,.05f),Bronze);
            }
            for (int a = -1; a <= 1; a += 2)
                s.Box(middle + right*1.94f*a,new Vector3(.11f,.14f,length),trim,pitch:pitch);
        }

        void Boundary(Stonework s, int side, RoomData room, RoomData destination, DungeonDoorData door)
        {
            int yaw = side*90;
            var q = Quaternion.Euler(0,yaw,0);
            void WallSpan(float leftEdge, float rightEdge, float low, float high)
            {
                if (high <= low) return;
                var size = new Vector3(rightEdge-leftEdge,high-low,1);
                var center = q*new Vector3((leftEdge+rightEdge)/2,(low+high)/2,20.5f);
                Block(s,center,side%2 == 0 ? size : new Vector3(1,size.y,size.x),Wall);
            }
            WallSpan(-20,-3,-6,18);
            WallSpan(3,8,-6,18);
            WallSpan(12,20,-6,18);
            if (door != null)
            {
                float y = door.Position.y;
                WallSpan(8,12,-6,y);
                WallSpan(8,12,y+4,18);
                var p = door.ChamberCenter-room.Center;

                Block(s,p+up*4.5f,new Vector3(12,1,12),Basalt);
                Block(s,p+up*2+forward*6,new Vector3(12,4,1),Wall);
                for (int sign = -1; sign <= 1; sign += 2)
                    Block(s,p+up*2+sign*right*6,new Vector3(1,4,12),Wall);
                s.Ring(p+up*.04f,3,.1f,.04f,Crimson,16,true);
                LightPool(s,p+up*3,Color.red,10);
            }
            else WallSpan(8,12,-6,18);

            for (int a = -1; a <= 1; a += 2)
            {
                var p = q*new Vector3(6*a,9,19.8f);
                s.Box(p,new Vector3(2.4f,4.6f,.2f),Cloth,yaw);
                s.Box(p,new Vector3(1.5f,1.5f,.3f),Gold,yaw,45);
                s.Box(p,new Vector3(1.1f,1.1f,.4f),Accent(room),yaw,45);
                // Stop the stringcourses at the jambs so no beam crosses an open passage.
                for (int j = 0; j < 4; ++j)
                {
                    float y = -4+j*6;
                    float start = destination != null && j == 1 ? 3 : 0;
                    void Beam(float x0, float x1) => s.Box(q*new Vector3(a*(x0+x1)/2,y,19.93f),
                        new Vector3(x1-x0,.28f,.3f),Basalt,yaw);
                    if (door != null && a > 0 && y >= door.Position.y && y <= door.Position.y+4)
                    {
                        Beam(start,8);
                        Beam(12,20);
                    }
                    else Beam(start,20);
                }
            }
            if (destination == null)
            {
                WallSpan(-3,3,-6,18);
                var medallion = q*new Vector3(0,3,19.45f);
                var hue = room.Tier == VaultRoomTier.Boss ? Flame : Accent(room);
                s.Box(medallion,new Vector3(4,4,.6f),Bronze,yaw,45);
                s.Box(medallion,new Vector3(3.65f,3.65f,.72f),Basalt,yaw,45);
                for (int j = 0; j < 8; j++)
                {
                    var spoke = Quaternion.Euler(0,0,j*45);
                    var ray = medallion+q*(spoke*up*1.58f+back*.42f);
                    s.Box(ray,new Vector3(.22f,.74f,.22f),hue,yaw,j*45);
                }
                s.Box(medallion,new Vector3(1.5f,1.5f,1),Gold,yaw,45);
                s.Box(medallion,new Vector3(1.23f,1.23f,1.1f),hue,yaw,45);
                if (room.Tier == VaultRoomTier.Boss || room.Tier == VaultRoomTier.Challenge)
                {
                    for (int j = -1; j <= 1; j+=2)
                    {
                        var p = q*new Vector3(j*3,0,17);
                        s.Halo(p+up*2.9f,4.6f,new Color(.68f,.17f,.02f));
                        s.Pillar(p,.67f,.42f,1.5f,Iron);
                        s.Pillar(p+up*1.5f,.34f,.93f,.55f,Gold);
                        s.Pillar(p+up*2,.74f,.01f,2.7f,hue);
                        s.Pillar(p+up*2,.86f,.01f,1.75f,Heart);
                    }
                }
                return;
            }
            WallSpan(-3,3,-6,0);
            WallSpan(-3,3,4.5f,18);
            var arch = destination.Tier == VaultRoomTier.Common ? room : destination;
            var light = Accent(arch);
            var inlay = arch.Tier == VaultRoomTier.Challenge ? Violet : arch.Tier == VaultRoomTier.Omega ? Green : Gold;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var p = q*new Vector3(sign*3.45f,2.3f,19.7f);
                s.Box(p,new Vector3(.9f,4.6f,1),Basalt,yaw);
                s.Box(p,new Vector3(.5f,4.6f,1.1f),inlay,yaw);
                s.Box(p,new Vector3(.23f,4.6f,1.2f),light,yaw);
                s.Box(q*new Vector3(sign*2.8f,4,19.5f),new Vector3(.55f,2.6f,1),Gold,yaw,-45*sign);
            }
            var plaque = q*new Vector3(0,4.8f,19.4f);
            s.Box(plaque,new Vector3(7.8f,.4f,1),light,yaw);
            s.Box(plaque,new Vector3(2,2,1.15f),Gold,yaw,45);
            s.Box(plaque,new Vector3(1.8f,1.8f,1.2f),Abyss,yaw,45);
            // Inlaid strokes respect depth, unlike the built-in always-on-top font.
            void Stroke(float x, float y, float length, float angle = 0)
            {
                var p = plaque + q*new Vector3(x,y,-.66f);
                s.Box(p,new Vector3(.115f,length,.12f),Heart,yaw,angle);
            }
            if (side == 0)
            {
                Stroke(-.33f,0,1);
                Stroke(.33f,0,1);
                Stroke(0,0,1.17f,34);
            }
            else if (side == 3)
            {
                Stroke(-.41f,0,.94f,14);
                Stroke(.41f,0,.94f,-14);
                Stroke(-.15f,-.17f,.67f,-28);
                Stroke(.15f,-.17f,.67f,28);
            }
            else
            {
                Stroke(0,.46f,.68f,90);
                Stroke(0,0,.68f,90);
                Stroke(0,-.46f,.68f,90);
                Stroke(-.31f,.23f,.5f);
                Stroke(side == 1 ? -.31f : .31f,-.23f,.5f);
            }
        }

        void Tunnel(RoomConnection link)
        {
            var s = Batch("Vault passage",(link.Start+link.End)*.5f,Quaternion.LookRotation(link.End-link.Start).eulerAngles.y);
            var pier = right*.4f;
            Block(s,pier+up*2.25f,new Vector3(2.2f,4.5f,2.2f),Wall);
            for (int i = 0; i < 4; i++)
                s.Box(pier+up*(.3f+i*1.3f),new Vector3(2.24f,.1f,2.24f),i%3 == 0 ? Gold : Rune);
            Block(s,down*.4f,new Vector3(8,.8f,16),Stone);
            Block(s,up*5,new Vector3(8,1,16),Wall);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var p = right*4.5f*sign+up*2.25f;
                Block(s,p,new Vector3(1,4.5f,16),Basalt);
                s.Box(p-right*.5f*sign,new Vector3(.15f,.08f,16),Rune);
                for (int j = -2; j <= 2; j++)
                    s.Box(p+forward*3*j,new Vector3(1.3f,4.5f,.42f),Stone);
            }
            s.FinishMesh();
        }

        static void Landmark(Stonework s, RoomData room)
        {
            var feature = room.Template;
            var hue = feature switch
            {
                ForgeFoundry => Flame, FrozenGauntlet => Cyan, CursedOssuary => Violet,
                SkyForgeOmega => Yellow, LivingCanopyOmega => Green, MotherlodeOmega => Blue,
                CentralSpire => Heart, SplitCanyon => Orange, SunkenCistern => Cyan, _ => Accent(room)
            };
            var tint = hue switch
            {
                Flame or Orange => new Color(1,.24f,.04f), Green => new Color(.16f,1,.38f),
                Blue or Cyan => new Color(.1f,.63f,1), Violet => new Color(.75f,.1f,1), _ => new Color(1,.69f,.22f)
            };
            LightPool(s,new Vector3(6,4,-5),tint,16);
            if (feature == CentralSpire)
                LightPool(s,new Vector3(-8,4,0),new Color(1,.67f,.29f),16);
            LightPool(s,new Vector3(-5,11,5),tint,18);
            LightPool(s,new Vector3(-4,-3,6),tint,13);
            float radius = room.Tier == VaultRoomTier.Boss ? 3.7f : 3;
            s.Ring(up*.03f,radius,.22f,.04f,Gold,24,true);
            s.Ring(up*.035f,radius-.25f,.08f,.04f,hue,24,true);
            if (room.Tier == VaultRoomTier.Boss)
            {
                for (int k = 0; k < 12; k++)
                {
                    var q = Quaternion.Euler(0,k*30,0);
                    var p = q*forward*3.5f;
                    s.Box(p+up*.08f,new Vector3(.41f,.045f,.41f),Heart,k*30+45);
                    s.Box(q*forward*5.9f+up*.055f,new Vector3(.09f,.035f,3.8f),Gold,k*30);
                }
            }
            switch (feature)
            {
                case SplitCanyon:
                    foreach (int sign in new[] { -1,1 })
                    {
                        s.Box(new Vector3(5*sign,-5.98f,0),new Vector3(2,.035f,39),Coal);
                        for (int j = -1; j <= 1; j++)
                            s.Box(new Vector3(sign*1.8f,11,9*sign+j*3),new Vector3(.36f,4,.4f),Oak);
                        s.Box(new Vector3(sign*1.8f,10,9*sign),new Vector3(.3f,.3f,7),Wood,pitch:25);
                    }
                    break;
                case SkyForgeOmega:
                    var anvil = new Vector3(0,13,-2);
                    s.Ring(anvil+up*.04f,1.85f,.12f,.06f,hue,16,true);
                    s.Pillar(anvil,1.5f,.67f,1.2f,Iron);
                    s.Pillar(anvil+up*.12f,1.5f,1.36f,.17f,Gold);
                    s.Pillar(anvil+up*.94f,.94f,.86f,.12f,Bronze);
                    s.Pillar(anvil+up*1.2f,.65f,1.45f,.64f,Flame);
                    s.Halo(anvil+up*2.35f,4,new Color(.65f,.25f,.04f));
                    for (int i = 0; i < 20; i++)
                    {
                        var spark = anvil+new Vector3(Mathf.Sin(i*4f)*1.65f,2.5f+i*.095f,Mathf.Cos(i*3f)*.66f);
                        s.Box(spark,new Vector3(.035f,.08f,.035f),Heart,tilt:i*33);
                    }
                    s.Box(anvil+up*2,new Vector3(3.6f,.55f,1.7f),Iron);
                    s.Box(anvil+up*2.3f,new Vector3(3.6f,.07f,1.7f),Flame);
                    s.Box(anvil+up*1.81f,new Vector3(3.63f,.08f,1.74f),Gold);
                    for (int j = -3; j <= 3; ++j)
                        s.Box(anvil+new Vector3(j*.49f,2.04f,0),new Vector3(.18f,.18f,1.74f),hue,tilt:45);

                    var wheel = anvil+up*2.45f+forward*1.2f;
                    s.Ring(wheel,2.15f,.34f,.34f,Bronze,24);
                    s.Ring(wheel,1.99f,.08f,.39f,hue,24);
                    for (int i = 0; i < 12; i++)
                    {
                        var d = Quaternion.Euler(0,0,i*30)*up;
                        s.Box(wheel+d*2.28f,new Vector3(.39f,.43f,.41f),Gold,tilt:i*30);
                        s.Box(wheel+d*1.71f,new Vector3(.13f,.38f,.16f),hue,tilt:i*30);
                    }
                    // A suspended forge hammer and a pair of incandescent chain hoists.
                    var head = anvil+new Vector3(-.35f,3.16f,0);
                    var tilt = Quaternion.Euler(0,0,-32);
                    s.Box(head+tilt*up*.91f,new Vector3(.22f,2.12f,.23f),Oak,tilt:-32);
                    for (int i = 0; i < 4; i++)
                        s.Box(head+tilt*up*(.52f+.45f*i),new Vector3(.3f,.13f,.31f),Gold,tilt:-32);
                    s.Box(head,new Vector3(1.55f,.69f,.73f),Iron,tilt:-32);
                    s.Box(head,new Vector3(.49f,.49f,.77f),Gold,tilt:13);
                    s.Box(head,new Vector3(.34f,.34f,.8f),Green,tilt:13);
                    for (int j = -1; j <= 1; j+=2)
                    {
                        s.Box(head+tilt*right*(j*.72f),new Vector3(.27f,.85f,.88f),Gold,tilt:-32);
                        s.Box(head+tilt*right*(j*.51f),new Vector3(.12f,.73f,.76f),hue,tilt:-32);
                        var chain = anvil+right*j*2.38f;
                        for (int i = 0; i < 8; i++)
                        {
                            var link = chain+up*(4.9f-i*.33f);
                            s.Box(link,new Vector3(i%2 == 0 ? .19f : .09f,.43f,.11f),i%2 == 0 ? Gold : Bronze);
                        }
                        s.Pillar(chain+up*2,.04f,.27f,.53f,hue,5);
                        s.Halo(chain+up*2.2f,1.25f,new Color(.56f,.31f,.07f));
                    }
                    LightPool(s,anvil+up*3+back*2,new Color(1,.5f,.12f),11);
                    break;
                case LivingCanopyOmega:
                    for (int k = 0; k < 12; ++k)
                    {
                        var dir = Quaternion.Euler(0,k*30,0)*forward;
                        s.Box(dir*7+up*16,new Vector3(.6f,.6f,6),Oak,k*30,pitch:-18);
                        s.Pillar(dir*10+up*16.4f,2.8f,.36f,1.6f,k%2 == 0 ? Green : Cloth);
                    }
                    break;
            }
        }

        // Insets sit just outside the matching solid. Keep the collision plane
        // continuous across individual courses, windows and luminous grilles.
        static void Facade(Stonework s, RoomData room, Bounds bounds)
        {
            var feature = room.Template;
            var skin = feature switch
            {
                FrozenGauntlet => Snow, LivingCanopyOmega => Wood,
                CentralSpire => Stone, SplitCanyon => Ash,
                ForgeFoundry or SkyForgeOmega => Iron,
                CursedOssuary or MotherlodeOmega => Basalt,
                CitadelAmphitheater when room.Tier == VaultRoomTier.Common => Wood,
                _ => Wall
            };
            var light = feature switch
            {
                SunkenCistern or FrozenGauntlet => Cyan, CentralSpire => Heart,
                LivingCanopyOmega => Green, MotherlodeOmega or CursedOssuary => Violet,
                ForgeFoundry => Flame, _ => Accent(room)
            };
            Block(s,bounds.center,bounds.size,skin);
            float h = bounds.size.y;
            for (int side = 0; side < 4; side++)
            {
                int yaw = side*90;
                var q = Quaternion.Euler(0,yaw,0);
                float w = side%2 == 0 ? bounds.size.x : bounds.size.z;
                float depth = side%2 == 0 ? bounds.size.z : bounds.size.x;
                var face = bounds.center+q*forward*(depth/2)-up*(h/2);
                void Panel(float x,float y,float width,float height,float relief,Finish finish,float tilt = 0) =>
                    s.Box(face+q*right*x+up*y,new Vector3(width,height,relief),finish,yaw,tilt);
                for (float y = .3f; y < h; y += feature == SplitCanyon ? 1.3f : 3)
                    Panel(0,y,w,.22f,.14f,feature == LivingCanopyOmega ? Oak : Bronze);
                Panel(0,h-.25f,w,.1f,.2f,light);
                if (w < 1.5f) continue;
                int bays = Mathf.Max(1,Mathf.RoundToInt(w/2));
                float span = w/bays;
                for (int j = 0; j < bays; j++)
                {
                    float x = (j+.5f)*span-w/2;
                    switch (feature)
                    {
                        case CentralSpire:
                            Panel(x-span*.45f,h/2,.16f,h,.26f,Wood);
                            for (float y = 2; y < h; y += 6.5f)
                            {
                                Panel(x,y,1,1.65f,.13f,Wood);
                                Panel(x,y,.72f,1.35f,.16f,light);
                                Panel(x,y,.1f,1.4f,.2f,Iron);
                                Panel(x,y,.85f,.12f,.2f,Iron);
                                Panel(x,y+1,.98f,.22f,.42f,Cloth);
                            }
                            break;
                        case CitadelAmphitheater when room.Tier == VaultRoomTier.Common:
                            for (float y = .55f; y < h-.45f; y += .8f)
                            {
                                Panel(x,y-.25f,span,.1f,.31f,Oak);
                                for (int book = 0; book < 6; book++)
                                    Panel(x+(book-2.5f)*span/6,y+.1f,span/7,.48f+.05f*(book%3),.2f,
                                        (book+j)%3 == 0 ? Cloth : book%2 == 0 ? Gold : Iron);
                            }
                            break;
                        case ForgeFoundry:
                        case SkyForgeOmega:
                            Panel(x,h/2,span*.8f,h-.8f,.2f,Basalt);
                            Panel(x,h*.4f,.72f,h*.62f,.23f,light);
                            for (float y = 1; y < h*.73f; y += .7f)
                                Panel(x,y,1,.23f,.32f,Iron);
                            break;
                        case CursedOssuary:
                            Panel(x,2,1.27f,2.5f,.18f,Abyss);
                            Panel(x,2,.8f,.8f,.24f,Snow,45);
                            Panel(x,2,.45f,.45f,.28f,Violet,45);
                            break;
                        case FrozenGauntlet:
                        case MotherlodeOmega:
                            Panel(x,h*.52f,.75f,h*.72f,.21f,j%2 == 0 ? light : Blue,j%2 == 0 ? 6 : -6);
                            Panel(x,h*.4f,.26f,h*.4f,.25f,White,-5);
                            break;
                        case SplitCanyon:
                            Panel(x,h*.45f,.1f,h*.72f,.16f,Basalt,7);
                            break;
                        default:
                            Panel(x,h/2,span*.64f,h-.8f,.18f,feature == LivingCanopyOmega ? Oak : Basalt);
                            Panel(x,h/2,.15f,h-.9f,.23f,light);
                            Panel(x,h*.55f,.75f,.75f,.26f,Gold,45);
                            Panel(x,h*.55f,.5f,.5f,.3f,light,45);
                            break;
                    }
                }
            }
        }
    }
}
