using Ashenfall.Core;
using UnityEngine;
using static UnityEngine.Vector3;
using static Ashenfall.World.Finish;

namespace Ashenfall.World
{
    internal static partial class WorldSculpture
    {
        public static void Portal(Stonework s, bool astral)
        {
            float r = astral ? 1.55f : 2.72f;
            var center = up * (r + .15f);
            var glow = astral ? Flame : Rune;
            s.Ring(center, r, .44f, .67f, Bronze);
            s.Ring(center, r - .25f, .14f, .72f, glow);
            s.Ring(center, r + .23f, .08f, .33f, Gold);
            for (int k = 0; k < 12; k++)
            {
                var q = Quaternion.Euler(0, 0, k * 30);
                var point = center + q * up * r;
                s.Box(point,new Vector3(.46f,.46f,.79f),Gold,tilt:k * 30 + 45);
                s.Box(point,new Vector3(.26f,.26f,.84f),glow,tilt:k * 30 + 45);
                s.Box(center + q * up * (r * .56f),new Vector3(.09f,.35f,.14f),glow,tilt:k * 30);
            }
            s.Box(center,new Vector3(r * .45f,r * .45f,.31f),Gold,tilt:45);
            s.Box(center,new Vector3(r * .36f,r * .36f,.44f),glow,tilt:45);
            s.Pillar(zero,r * .74f,r * .63f,.3f,Stone);
            s.Pillar(up * .3f,r * .65f,r * .64f,.08f,Gold);
            s.Solid(center, new Vector3(2*r, 2*r, .65f));
        }

        public static void Vendor(Stonework s, Finish robe)
        {
            s.Pillar(zero,.45f,.29f,.94f,robe);
            s.Pillar(up * .9f,.28f,.4f,.58f,robe);
            s.Pillar(up * .92f,.34f,.34f,.09f,Gold);
            s.Pillar(up * 1.45f,.3f,.18f,.49f,Wood);
            s.Box(up * 1.67f + forward * .14f,new Vector3(.34f,.35f,.25f),Skin);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Box(new Vector3(k * .09f,1.7f,.27f),new Vector3(.06f,.04f,.02f),Abyss);
                s.Box(new Vector3(k * .41f,1.22f,0),new Vector3(.22f,.55f,.29f),robe,tilt:k*10);
                s.Box(new Vector3(k * .41f,.96f,.15f),new Vector3(.19f,.17f,.34f),Skin);
                s.Pillar(new Vector3(k * .36f,1.34f,0),.23f,.13f,.2f,Bronze);
            }
        }

        public static void Chest(Stonework s, bool cursed)
        {
            s.Box(up * .44f,new Vector3(1.64f,.85f,1),cursed ? Cloth : Wood);
            for (int i = -2; i <= 2; i++)
            {
                float angle = i * 34;
                var p = up * .8f + Quaternion.Euler(angle,0,0) * up * .45f;
                s.Box(p,new Vector3(1.62f,.12f,.235f),cursed ? Banner : Oak,pitch:angle);
                for (int sign = -1; sign <= 1; sign += 2)
                    s.Box(p + right * .63f * sign,new Vector3(.15f,.18f,.208f),Bronze,pitch:angle);
            }
            for (int sign = -1; sign <= 1; sign += 2)
                s.Box(up * .44f + right * sign * .63f,new Vector3(.161f,.9f,1.09f),Bronze);
            s.Box(up * .8f,new Vector3(1.72f,.12f,1.12f),Gold);
            s.Box(up * .73f,new Vector3(.34f,.34f,1.16f),cursed ? Crimson : Rune,tilt:45);
            s.Solid(up * .64f,new Vector3(1.68f,1.28f,1.1f));
        }

        public static void Shrine(Stonework s, ShrineType type)
        {
            var glow = type switch
            {
                ShrineType.Frenzy => Crimson, ShrineType.ConduitLightning => Blue,
                ShrineType.Invulnerability => White, ShrineType.Fortune => Yellow, _ => Green
            };
            s.Pillar(zero, .9f,.69f,.3f,Stone);
            s.Pillar(up * .3f,.54f,.31f,1.1f,Basalt);
            s.Pillar(up * 1.4f,.46f,.58f,.16f,Gold);
            s.Ring(up * 2.26f,.79f,.09f,.12f,Bronze,12);
            s.Pillar(up * 1.63f,.01f,.33f,.63f,glow,5);
            s.Pillar(up * 2.26f,.33f,.01f,.63f,glow,5);
            s.Ring(up * .02f,1.1f,.07f,.03f,glow,16,true);
            s.Solid(up * 1.4f,new Vector3(1.12f,2.8f,1.12f));
        }

        public static void Target(Stonework s, TargetKind type)
        {
            switch (type)
            {
                case TargetKind.Dummy:
                    s.Pillar(zero,.58f,.39f,.25f,Iron);
                    s.Pillar(up * .25f,.15f,.15f,1.75f,Oak);
                    s.Pillar(up * .88f,.37f,.46f,.83f,Wood);
                    s.Box(up * 1.55f,new Vector3(1.68f,.25f,.22f),Oak);
                    s.Pillar(up * 1.85f,.29f,.22f,.47f,Oak);
                    s.Pillar(up * 2.26f,.37f,.06f,.22f,Iron);
                    for (int i = 0; i < 3; i++)
                        s.Ring(up * 1.38f + forward * .46f,.12f + i * .14f,.13f,.1f,i == 1 ? Snow : Banner,16);
                    s.Solid(up * 1.2f,new Vector3(1.1f,2.4f,.98f));
                    break;
                case TargetKind.SecretWall:
                    for (int j = 0; j < 6; j++)
                    for (int k = -1; k < 2; k++)
                        s.Box(new Vector3(2*k,.5f+j,0),new Vector3(1.98f,.98f,.62f),j % 2 == 0 ? Wall : Stone);
                    for (int i = 0; i < 7; i++)
                        s.Box(up * (.32f + i * .60f), new Vector3(.05f,.73f,.65f),Rune,tilt:i % 2 == 0 ? 40 : -40);
                    s.Solid(up * 3,new Vector3(6,6,.64f));
                    break;
                case TargetKind.Crate:
                    s.Box(up * .6f,one * 1.2f,Wood);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        s.Box(up * (.6f + i * .51f),new Vector3(1.29f,.16f,1.29f),Oak);
                        s.Box(up * .6f + forward * (.606f * i),new Vector3(.14f,1.43f,.048f),Oak,tilt:i * 45);
                        s.Box(up * .6f + right * (.606f * i),new Vector3(.14f,1.43f,.048f),Oak,yaw:90,tilt:i * 45);
                    }
                    s.Solid(up * .6f,one * 1.23f);
                    break;
                case TargetKind.Urn:
                    s.Pillar(zero,.22f,.43f,.6f,Stone);
                    s.Pillar(up * .6f,.44f,.2f,.37f,Ash);
                    s.Pillar(up * .97f,.22f,.29f,.11f,Gold);
                    s.Pillar(up * 1.08f,.22f,.22f,.01f,Abyss);
                    s.Solid(up * .54f,new Vector3(.72f,1.08f,.72f));
                    break;
                default:
                    s.Pillar(zero,.44f,.53f,.65f,Scarlet);
                    s.Pillar(up * .65f,.53f,.44f,.65f,Scarlet);
                    for (int j = 0; j < 3; j++)
                        s.Pillar(up * (.08f + j * .52f),.55f,.55f,.11f,j == 1 ? Coal : Iron);
                    s.Pillar(up * 1.28f,.08f,.03f,.27f,Flame);
                    s.Solid(up * .66f,new Vector3(.96f,1.32f,.96f));
                    break;
            }
        }

        public static void Beam(Stonework s, Rarity rarity)
        {
            Finish glow = White + (int)rarity;
            float h = 1.1f + (int)rarity * .62f;
            s.Pillar(zero,.31f,.22f,.14f,Bronze);
            s.Pillar(up * .14f,.17f,.01f,.37f,glow,5);
            s.Pillar(up * .17f,.066f,.012f,h,glow,6);
            s.Ring(up * .04f,.44f,.043f,.028f,glow,12,true);
            if (rarity < Rarity.Legendary) return;
            s.Ring(up * .04f,.58f,.026f,.028f,glow,12,true);
            for (int i = 0; i < 4; i++)
            {
                var p = Quaternion.Euler(0, i * 90, 0) * forward * .12f;
                s.Pillar(p + up * .16f,.019f,.003f,h * .82f,glow,4);
            }
        }
    }
}
