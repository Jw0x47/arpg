using Ashenfall.Core;
using UnityEngine;
using static UnityEngine.Vector3;
using static Ashenfall.World.Finish;
using static Ashenfall.Core.VaultInteractionKind;

namespace Ashenfall.World
{
    internal static partial class WorldSculpture
    {
        public static void Reliquary(Stonework s, VaultChestKind kind)
        {
            if (kind == VaultChestKind.Wooden) { Chest(s,false); return; }
            var glow = kind switch
            {
                VaultChestKind.Ornate => Crimson, VaultChestKind.Gilded => Yellow,
                VaultChestKind.Living => Green, _ => Violet
            };
            bool living = kind == VaultChestKind.Living;
            var metal = living ? Oak : kind == VaultChestKind.Ornate ? Iron : Gold;
            s.Box(up*.53f,new Vector3(1.72f,.94f,1.05f),living ? Wood : Basalt);
            s.Box(up*.14f,new Vector3(1.84f,.22f,1.16f),metal);
            s.Box(up*.86f,new Vector3(1.78f,.09f,1.13f),glow);
            s.Box(up, new Vector3(1.85f,.17f,1.2f),metal);
            s.Box(up*.73f,new Vector3(.48f,.48f,1.22f),Gold,tilt:45);
            s.Box(up*.73f,new Vector3(.33f,.33f,1.25f),glow,tilt:45);
            for (int a = -1; a <= 1; a+=2)
            {
                var side = right*.68f*a;
                s.Box(side+up*.53f,new Vector3(.18f,.96f,1.15f),metal);
                switch (kind)
                {
                    case VaultChestKind.Living:
                        for (int j = 0; j < 3; j++)
                            s.Box(side+up*(1.12f+.16f*j)+forward*(j-1)*.32f,
                                new Vector3(.21f,.63f,.2f),Green,tilt:a*(j*30-45));
                        break;
                    case VaultChestKind.Ornate:
                        s.Pillar(side+up,.24f,.01f,.55f,Gold,5);
                        s.Box(side*.62f+up*.55f,new Vector3(.1f,.39f,1.14f),Crimson,tilt:25*a);
                        break;
                    case VaultChestKind.Gilded:
                        for (int j = 0; j < 3; j++)
                            s.Box(side*.64f+up*(1.14f+.12f*j),new Vector3(.76f,.12f,.88f-.17f*j),j==1 ? Yellow : Gold);
                        break;
                    case VaultChestKind.Altar:
                        s.Box(side+up*1.21f,new Vector3(.22f,1,.4f),Gold,tilt:-a*35);
                        s.Box(side+up*1.39f,new Vector3(.14f,.67f,.42f),Violet,tilt:-a*35);
                        break;
                }
            }
            if (kind == VaultChestKind.Altar) Crystal(s,up*1.1f,.31f,.88f,Violet);
            s.Solid(up*.67f,new Vector3(1.8f,1.34f,1.16f));
        }

        static void Crystal(Stonework s, Vector3 p, float radius, float h, Finish glow)
        {
            s.Pillar(p,.01f,radius,h*.5f,glow,5);
            s.Pillar(p+up*(h*.5f),radius,.01f,h*.5f,glow,5);
        }

        public static void Cage(Stonework s, bool champion)
        {
            var hue = champion ? Crimson : Violet;
            s.Halo(up*1.2f,2.5f,champion ? new Color(.55f,.03f,.07f) : new Color(.38f,.05f,.55f));
            s.Ring(up*.03f,1.4f,.11f,.05f,hue,12,true);
            s.Pillar(zero,1.14f,.96f,.32f,Iron);
            s.Pillar(up*.32f,.98f,.98f,.08f,hue);
            Crystal(s,up*.5f,.48f,1.4f,hue);
            s.Ring(up*1.2f,.57f,.06f,.09f,Heart,8);
            for (int j = 0; j < 8; ++j)
            {
                var p = Quaternion.Euler(0,j*45,0)*forward*.82f;
                s.Box(p+up*1.18f,new Vector3(.12f,1.8f,.12f),Iron,j*45);
                s.Box(p+up*1.18f,new Vector3(.23f,.23f,.22f),hue,j*45,45);
                s.Pillar(p+up*2.22f,.17f,.01f,j%2 == 0 ? .62f : .38f,champion ? Gold : Iron,5);
            }
            s.Pillar(up*2,.98f,1.07f,.22f,champion ? Gold : Bronze);
            s.Pillar(up*2.22f,.93f,.93f,.08f,hue);
            s.Solid(up*1.15f,new Vector3(1.64f,2.3f,1.64f));
        }

        public static void Pad(Stonework s)
        {
            s.Halo(up*.55f,2.8f,new Color(.03f,.38f,.55f));
            s.Pillar(zero,1.55f,1.42f,.09f,Iron,12);
            s.Ring(up*.1f,1.3f,.12f,.05f,Cyan,16,true);
            s.Ring(up*.11f,.82f,.06f,.06f,Gold,8,true);
            float[] windHeights = { 3.2f, 6.5f, 9.8f, 12.6f };
            float[] windRadii = { 1.18f, 1.12f, 1.07f, 1.02f };
            for (int i = 0; i < windHeights.Length; i++)
                s.Ring(up * windHeights[i], windRadii[i], .055f, .04f, i % 2 == 0 ? Cyan : Gold, 16, true);
            for (int j = 0; j < 6; ++j)
            {
                var q = Quaternion.Euler(0,j*60,0);
                var p = q*forward*1.12f;
                for (int a = -1; a <= 1; a+=2)
                    s.Box(p+q*right*.1f*a+up*.43f,new Vector3(.31f,.085f,.1f),Cyan,j*60,-a*45);
                s.Pillar(p+up*.7f,.035f,.002f,1+j%3,Cyan,4);
                s.Pillar(p+up*.7f,.025f,.008f,11.7f,j%2 == 0 ? Cyan : Gold,4);
            }
        }

        public static void SkullDoor(Stonework s)
        {
            s.Box(up*2,new Vector3(4,4,.52f),Iron);
            for (int j = -4; j <= 4; ++j)
                s.Box(right*j*.45f+up*2,new Vector3(.12f,4,.64f),Bronze);
            s.Box(up*2,new Vector3(2,2,.74f),Gold,tilt:45);
            s.Box(up*2,new Vector3(1.84f,1.84f,.78f),Abyss,tilt:45);
            s.Box(up*2.22f,new Vector3(1.46f,1.08f,1),Yellow);
            for (int a = -1; a <= 1; a+=2)
                s.Box(right*.31f*a+up*2.18f,new Vector3(.37f,.32f,1.1f),Abyss,tilt:25*a);
            for (int a = -1; a <= 1; a++)
                s.Box(right*.28f*a+up*1.55f,new Vector3(.2f,.4f,.88f),Yellow);
            s.Solid(up*2,new Vector3(4,4,.8f));
        }

        public static void Table(Stonework s)
        {
            for (int a = -1; a <= 1; a+=2)
            {
                s.Box(right*a*1.22f+up*1.28f,new Vector3(.2f,2.56f,.3f),Wood);
                s.Pillar(right*a*1.22f+up*2.56f,.19f,.02f,.49f,Gold);
            }
            s.Box(up*1.85f,new Vector3(2.35f,1.34f,.17f),Oak);
            s.Box(up*2.52f,new Vector3(2.65f,.1f,.32f),Gold);
            s.Box(up*1.13f,new Vector3(2.82f,.22f,1.22f),Wood);
            s.Box(up*.56f,new Vector3(2.2f,1,.77f),Cloth);
            for (int j = -1; j <= 1; j++)
            {
                var p = new Vector3(j*.72f,1.89f,-.11f);
                s.Box(p,new Vector3(.59f,.94f,.04f),Glass,tilt:j*6);
                s.Box(p+back*.05f+up*.16f,new Vector3(.23f,.23f,.03f),Scarlet,tilt:45);
                for (int k = 0; k < 3; k++)
                    s.Box(p+back*.06f+down*(.1f+k*.085f),new Vector3(.37f,.04f,.02f),Wood);
                s.Pillar(p+down*.65f+back*.27f,.12f,.12f,.06f*(j+2),Gold);
            }
            s.Solid(up*1.3f,new Vector3(2.62f,2.6f,.94f));
        }

        public static void Relic(Stonework s, VaultInteractionKind kind, PatronId patron)
        {
            if (kind == CoinPile || kind == VaultOre)
            {
                float height = kind == CoinPile ? .8f : 1.55f;
                s.Solid(up*(height/2),new Vector3(1.4f,height,1.4f));
                for (int j = 0; j < 7; j++)
                {
                    var p = j == 0 ? zero : Quaternion.Euler(0,j*60,0)*forward*.46f;
                    if (kind == VaultOre)
                    {
                        s.Pillar(p,.34f,.27f,.36f,Iron,5);
                        Crystal(s,p,.27f,j == 0 ? 1.75f : .74f+j*.11f,j%2 == 0 ? Cyan : Violet);
                    }
                    else for (int k = 0; k < (j == 0 ? 9 : j+1); k++)
                        s.Pillar(p+up*.08f*k,.22f,.22f,.075f,k%2 == 0 ? Gold : Yellow,7);
                }
                return;
            }
            var hue = kind switch
            {
                Monolith => Cyan, Lodestone => Violet, ScavengerAltar => Green, Brazier => Flame,
                PatronAltar => patron switch { PatronId.Ember => Crimson, PatronId.Rime => Cyan,
                    PatronId.Storm => Blue, _ => Violet }, _ => Yellow
            };
            s.Pillar(zero,1.1f,.81f,.3f,Stone);
            s.Pillar(up*.3f,.8f,.61f,.15f,Gold);
            s.Ring(up*.05f,1.32f,.12f,.04f,hue,12,true);
            switch (kind)
            {
                case Hourglass:
                    s.Pillar(up*.45f,.55f,.025f,.8f,Heart);
                    s.Pillar(up*1.25f,.025f,.55f,.8f,Yellow);
                    for (int a = -1; a <= 1; a+=2)
                        s.Pillar(right*.59f*a,.065f,.065f,2.05f,Bronze);
                    s.Pillar(up*2.05f,.7f,.7f,.17f,Gold);
                    break;
                case Monolith:
                    s.Pillar(up*.45f,.94f,.63f,2.8f,Basalt,4);
                    s.Pillar(up*3.25f,.63f,.01f,.89f,hue,4);
                    for (int j = 0; j < 3; j++)
                        s.Box(up*(1+j*.83f),new Vector3(.44f,.44f,1.32f),hue,tilt:45);
                    break;
                case Lodestone:
                    Crystal(s,up*.55f,.8f,2.9f,Violet);
                    s.Ring(up*2,1.53f,.11f,.19f,Violet,12);
                    s.Ring(up*2,1.7f,.06f,.11f,Gold,12);
                    return; // Walk through the crystal to extract.
                default:
                    s.Pillar(up*.45f,.55f,.38f,.77f,Basalt);
                    s.Pillar(up*1.22f,.45f,1,.51f,Bronze);
                    s.Pillar(up*1.73f,1,.95f,.12f,hue);
                    if (kind == PatronAltar) s.Ring(up*2.54f,.85f,.12f,.16f,Gold,8);
                    if (kind != Brazier) Crystal(s,up*1.9f,.39f,1.2f,hue);
                    else s.Pillar(up*1.85f,.32f,.03f,.52f,Flame);
                    break;
            }
            s.Solid(up*1.18f,new Vector3(1.23f,2.36f,1.23f));
        }
    }
}
