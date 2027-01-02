using Ashenfall.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static Ashenfall.World.Finish;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    internal sealed partial class Architecture
    {
        readonly WorldRuntime world;
        readonly DungeonLayoutData map;
        readonly DeterministicRng rng;
        readonly bool town, ice;

        public Architecture(WorldRuntime world)
        {
            this.world = world;
            map = world.Layout;
            rng = new DeterministicRng(map.Seed);
            town = map.Act == ActId.Sanctuary;
            ice = map.Act == ActId.FrostspireBastion;
        }

        Stonework Batch(string name, Vector3 position, float yaw = 0)
            => new(world.Palette, world.transform, name, position, yaw);

        public void Build()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ice ? new Color(.34f,.43f,.54f) : new Color(.29f,.29f,.42f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = world.Palette.Fog;
            RenderSettings.fogDensity = town ? .024f : .034f;
            var sun = new GameObject("Raking moonlight").AddComponent<Light>();
            sun.transform.SetParent(world.transform, false);
            sun.type = LightType.Directional;
            sun.color = town ? new Color(1,.79f,.61f) : new Color(.78f,.87f,1);
            sun.intensity = town ? .62f : .44f;
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);

            if (map.IsVault)
            {
                RenderSettings.fogDensity = .0085f;
                var (sunTint, sunIntensity, ambTint) = map.Theme switch
                {
                    VaultTheme.VerdantOvergrowth => (new Color(1f, .92f, .76f), .95f, new Color(.42f, .47f, .31f)),
                    VaultTheme.FrostspireCaverns => (new Color(.82f, .93f, 1f), .9f, new Color(.38f, .48f, .60f)),
                    VaultTheme.CinderforgeFoundry => (new Color(1f, .67f, .42f), .78f, new Color(.44f, .29f, .27f)),
                    VaultTheme.SunkenCrypts => (new Color(.74f, .95f, .88f), .72f, new Color(.27f, .38f, .41f)),
                    _ => (new Color(.86f, .78f, 1f), .78f, new Color(.34f, .28f, .48f))
                };
                sun.color = sunTint;
                sun.intensity = sunIntensity;
                RenderSettings.ambientLight = ambTint;
                VaultHorizon();
                for (int i = 0; i < map.Rooms.Count; i++) VaultRoom(i);
                foreach (var link in map.Connections) OpenCauseway(link);
                return;
            }

            var sky = Batch("Horizon", zero);
            sky.Box(down * 11, new Vector3(420, 1, 420), Pool);
            sky.Box(up * 90, new Vector3(500, 1, 500), Wall);
            for (int i = 0; i < 4; i++)
            {
                var dir = Quaternion.Euler(0, i * 90, 0);
                sky.Box(dir * forward * 185, new Vector3(368.96f, 200, 1), Wall, i * 90);
                for (int j = -5; j <= 5; j++)
                {
                    var basePos = dir * new Vector3(j * 9, -13 - .055f * (j + 5) - .014f * i, town ? 36 : 120);
                    float h = rng.Range(18, 42);
                    sky.Pillar(basePos, 7, 3, h, Basalt, 6);
                    sky.Pillar(basePos + up * h, 4, .01f, 12, ice ? Snow : Wall, 6);
                }
            }
            sky.FinishMesh();
            for (int i = 0; i < map.Rooms.Count; i++) Deck(i);
            foreach (var c in map.Connections) Link(c);
            if (town) Market();
        }

        static void LightPool(Stonework s, Vector3 p, Color tint, float range)
        {
            var point = new GameObject("Firelight").AddComponent<Light>();
            point.transform.SetParent(s.Root, false);
            point.transform.localPosition = p;
            point.type = LightType.Point;
            point.renderMode = LightRenderMode.ForceVertex;
            point.color = tint;
            point.range = range;
            point.intensity = 2.1f;
        }

        void Fire(Stonework s, Vector3 p, bool cold)
        {
            s.Halo(p + up * 1.75f,1.85f,cold ? new Color(.03f,.18f,.38f) : new Color(.48f,.16f,.02f));
            LightPool(s,p + up * 1.9f,cold ? new Color(.12f,.54f,1) : new Color(1,.29f,.04f),7);
            s.Pillar(p, .45f, .21f, .22f, Bronze);
            s.Pillar(p + up * .22f, .16f, .23f, .8f, Iron);
            s.Pillar(p + up, .22f, .48f, .32f, Gold);
            s.Pillar(p + up * 1.32f, .32f, .01f, .96f, cold ? Rune : Flame, 6);
            for (int i = -1; i <= 1; i++)
                s.Pillar(p + new Vector3(.265f * i, 1.327f + Mathf.Abs(i) * .006f, -.14f), .15f, .01f, i == 0 ? .64f : .42f, cold ? White : Heart, 5);
        }

        static void Column(Stonework s, Vector3 p, float height)
        {
            s.Pillar(p, 1, .82f, .46f, Basalt);
            s.Pillar(p + up * .46f, .86f, .68f, .22f, Bronze);
            s.Pillar(p + up * .68f, .63f, .55f, height - 1, Wall);
            for (int i = 0; i < 3; i++)
                s.Pillar(p + up * (i == 2 ? height - .7f : .8f + i * .25f), .69f, .69f, .09f, Gold);
            s.Pillar(p + up * (height - .32f), .73f, 1, .42f, Stone);
            s.Solid(p + up * (height / 2), new Vector3(1.35f, height, 1.35f));
        }

        void Deck(int index)
        {
            var room = map.Rooms[index];
            var s = Batch(room.Type.ToString(), room.Center);
            float x = room.Size.x / 2, z = room.Size.z / 2;
            s.Box(down * .86f, new Vector3(x * 2, 1.4f, z * 2), Basalt);
            s.Solid(down * .5f, new Vector3(x * 2, 1, z * 2));
            for (float a = 1 - x; a < x; a += 2)
            for (float b = 1 - z; b < z; b += 2)
            {
                var tile = new Vector3(a, -.1f, b);
                s.Box(tile, new Vector3(1.972f, .2f, 1.972f),
                    rng.Chance(.27f) ? Ash : rng.Chance(.25f) ? Stone : Wall, rng.Range(0, 4) * 90);
                if (Mathf.Abs(a) == 1)
                    s.Box(tile + new Vector3(a * .9f, .105f, 0), new Vector3(.1f,.015f,2), Bronze);
            }
            if (x >= 10 || index == 0)
            {
                float radius = x * .36f;
                s.Ring(up * .025f, radius, .22f, .03f, Bronze, 32, true);
                s.Ring(up * .026f, radius - .28f, .05f, .03f, Rune, 32, true);
                for (int n = 0; n < 8; n++)
                {
                    var d = Quaternion.Euler(0, n * 45, 0) * forward;
                    s.Box(d * radius + up * .05f, new Vector3(.45f,.03f,.45f), Gold, n * 45 + 45);
                }
            }
            if (!town && x >= 10)
            {
                foreach (int sign in new[] { -1, 1 })
                foreach (int other in new[] { -1, 1 })
                {
                    var p = new Vector3(sign * (x - 3), 0, other * (z - 3));
                    Column(s, p, 8);
                    Fire(s, p - right * sign * 1.4f, ice);
                    var d = -p.normalized;
                    float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    for (int j = 0; j < 6; j++)
                    {
                        float alpha = (j + .5f) * Mathf.PI / 12;
                        s.Box(p + d * (p.magnitude * (1 - Mathf.Cos(alpha))) + up * (8 + 5 * Mathf.Sin(alpha)),
                            new Vector3(1, 1, p.magnitude * .28f), j % 2 == 0 ? Stone : Wall, yaw, 0, alpha * Mathf.Rad2Deg - 90);
                    }
                }
                s.Box(up * 14, new Vector3(x * 2, 1, z * 2), Basalt);
                s.Pillar(up * 11, .15f, 1.8f, 2.5f, Rune);
            }
            for (int i = 0; i < 4; i++)
            {
                float yaw = 90 * i;
                Vector3 dir = Quaternion.Euler(0, yaw, 0) * forward;
                bool opening = false;
                foreach (var link in map.Connections)
                {
                    if (link.From != index && link.To != index) continue;
                    var edge = link.From == index ? link.Start : link.End;
                    if (Dot(edge - room.Center, dir) > 1) opening = true;
                }
                float half = i % 2 == 0 ? x : z;
                var across = Quaternion.Euler(0, yaw, 0) * right;
                var mid = dir * (i % 2 == 0 ? z : x);
                bool openAir = room.Type == RoomType.Balcony || room.Type == RoomType.Bridge;
                float gap = opening ? DungeonGenerator3D.PathWidth / 2 : 0;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float length = half - gap;
                    var center = mid + sign * across * (gap + length * .5f);
                    var size = i % 2 == 0 ? new Vector3(length, 0, .55f) : new Vector3(.55f, 0, length);
                    if (openAir)
                    {
                        Rail(s, center, length, yaw, across);
                        s.Solid(center + up * 1.25f, size + up * 2.5f);
                        continue;
                    }
                    float h = town ? 5 : x >= 10 ? 14 : 7;
                    s.Box(center + dir * .45f + up * h * .5f, new Vector3(length - .12f, h, 1), Basalt, yaw);
                    s.Solid(center + up * h * .5f, size + up * h);
                    int blocks = Mathf.CeilToInt(length / 2.5f);
                    float span = length / blocks;
                    for (int b = 0; b < blocks; b++)
                    {
                        var p = center + across * ((b + .5f) * span - length * .5f);
                        bool corner = b == (sign < 0 ? 0 : blocks - 1);
                        var brick = corner ? p - across * (sign * .095f) : p;
                        for (int layer = 0; layer < 5; layer++)
                            s.Box(brick + up * (.5f + layer), new Vector3(span - (corner ? .23f : .04f),.96f,.36f),
                                rng.Chance(.23f) ? Stone : Wall, yaw);
                        if (b % 2 == 0)
                        {
                            s.Box(p - dir * .22f + up * 3.4f, new Vector3(1.3f,3,.3f), Basalt, yaw);
                            for (int q = -1; q <= 1; q++)
                                s.Box(p - dir * .39f + across * (.34f * q) + up * 3.45f,
                                    new Vector3(.21f, q == 0 ? 2.6f : 1.8f,.06f), town ? Glass : Rune, yaw);
                        }
                    }
                    s.Box(center + up * .265f, new Vector3(length - .7f,.5f,.67f), Stone, yaw);
                    s.Box(center + up * (5 + (i % 2) * .012f), new Vector3(length - .64f,.28f,.7f), Bronze, yaw);
                    if (h > 6)
                        s.Box(center + up * 6, new Vector3(length,.8f,.9f), Wall, yaw);
                }
                if (!town && x >= 10 && !opening)
                    Monument(s,mid,across,dir,yaw);
                if (opening && !openAir)
                {
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var foot = mid + across * k * 3.85f;
                        Column(s, foot, 4);
                        Fire(s, foot - dir * 1.48f, ice);
                    }
                    for (int k = -6; k <= 6; k++)
                    {
                        float angle = k * 14;
                        var p = mid + up * (4 + 3.85f * Mathf.Cos(angle * Mathf.Deg2Rad))
                            - across * (3.85f * Mathf.Sin(angle * Mathf.Deg2Rad));
                        s.Box(p, new Vector3(.99f, k == 0 ? 1.55f : .93f, 1.25f), k == 0 ? Gold : Stone, yaw, angle);
                    }
                }
            }
            s.FinishMesh();
        }

        void Monument(Stonework s, Vector3 mid, Vector3 across, Vector3 dir, float yaw)
        {
            var center = mid + up * 6.8f - dir * .9f;
            s.Box(center, new Vector3(5.6f,12,.48f), Basalt,yaw);
            s.Box(center - dir * .28f,new Vector3(4.8f,11.8f,.27f),Cloth,yaw);
            for (int k = 0; k < 20; k++)
            {
                float angle = k * 18;
                float rad = angle * Mathf.Deg2Rad;
                var p = center - dir * .59f + (up * Mathf.Cos(rad) - across * Mathf.Sin(rad)) * 2.05f;
                s.Box(p,new Vector3(.67f,.19f,.27f),Gold,yaw,angle);
                s.Box(p - dir * .15f,new Vector3(.42f,.08f,.05f),Rune,yaw,angle);
            }
            var face = center - dir * .78f;
            if (map.Act == ActId.SunkenCatacombs)
            {
                // Ivory death mask with a tapered jaw and inset eyes.
                s.Box(face + up * .4f,new Vector3(2.32f,1.7f,.4f),Ash,yaw);
                s.Box(face - up * .6f,new Vector3(1.46f,.9f,.4f),Ash,yaw);
                for (int j = -2; j <= 2; j++)
                    s.Box(face - up * 1.25f + across * j * .26f,new Vector3(.21f,.39f,.4f),Stone,yaw);
                for (int j = -1; j <= 1; j += 2)
                {
                    var eye = face + up * .32f + across * j * .56f;
                    s.Box(eye - dir * .23f,new Vector3(.73f,.54f,.12f),Abyss,yaw,j * 25);
                    s.Box(eye - dir * .32f,new Vector3(.46f,.12f,.09f),Rune,yaw,j * 25);
                }
                s.Box(face - up * .32f - dir * .23f,new Vector3(.28f,.28f,.14f),Abyss,yaw,45);
            }
            else if (ice)
            {
                for (int j = 0; j < 6; j++)
                {
                    var spoke = up * Mathf.Cos(j * Mathf.PI / 3) - across * Mathf.Sin(j * Mathf.PI / 3);
                    s.Box(face + spoke * .9f,new Vector3(.15f,1.63f,.15f),Snow,yaw,j * 60);
                    s.Box(face + spoke * 1.35f,new Vector3(.48f,.48f,.22f),Rune,yaw,j * 60 + 45);
                }
                s.Box(face,new Vector3(.74f,.74f,.38f),Rune,yaw,45);
            }
            else
            {
                s.Box(face,new Vector3(1.74f,1.74f,.29f),Bronze,yaw,45);
                s.Box(face - dir * .17f,new Vector3(1.38f,1.38f,.23f),Rune,yaw,45);
                s.Box(face - dir * .35f,new Vector3(.35f,1.5f,.18f),Abyss,yaw);
                for (int j = -1; j <= 1; j += 2)
                {
                    var stream = mid + across * j * 4 - dir * .92f;
                    s.Box(stream + up * 4,new Vector3(1.45f,8,.31f),Pool,yaw);
                    for (int k = -2; k <= 2; k++)
                        s.Box(stream + across * .29f * k - dir * .17f + up * 3.95f,
                            new Vector3(.12f,7.8f,.03f), k % 2 == 0 ? Rune : Coal,yaw);
                    s.Box(stream + up * 8,new Vector3(2.23f,.57f,1.55f),Stone,yaw);
                    LightPool(s,stream + up * 2 - dir * .65f,new Color(1,.21f,.05f),8);
                }
            }
            for (int j = -1; j <= 1; j += 2)
            {
                var p = center + across * 2.9f * j;
                s.Box(p,new Vector3(.52f,13,1.4f),Stone,yaw);
                s.Box(p - dir * .75f,new Vector3(.12f,11,.12f),Bronze,yaw);
            }
        }

        static void Rail(Stonework s, Vector3 center, float length, float yaw, Vector3 across)
        {
            for (int y = 0; y < 3; y++)
                s.Box(center + up * (.12f + y * .43f), new Vector3(length,.13f,.17f), y == 2 ? Gold : Iron, yaw);
            int count = Mathf.CeilToInt(length / 2);
            for (int i = 0; i <= count; i++)
            {
                var p = center + across * (length * (i / (float)count - .5f));
                s.Pillar(p, .18f, .12f, 1.1f, Bronze, 6);
                s.Pillar(p + up * 1.1f, .14f, .01f, .22f, Rune, 6);
            }
        }

        void Link(RoomConnection c)
        {
            var delta = c.End - c.Start;
            float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            float length = new Vector2(delta.x, delta.z).magnitude;
            float pitch = -Mathf.Atan2(delta.y, length) * Mathf.Rad2Deg;
            var s = Batch(c.Type.ToString(), (c.Start + c.End) * .5f, yaw);
            var q = Quaternion.Euler(pitch, 0, 0);
            float span = delta.magnitude;
            const float width = DungeonGenerator3D.PathWidth;
            s.Solid(q * down * .4f, new Vector3(width, .8f, span), pitch);
            s.Box(q * down * .58f, new Vector3(width, .9f, span), Basalt, pitch: pitch);
            int n = Mathf.CeilToInt(length / (pitch == 0 ? 1 : .38f));
            for (int i = 0; i < n; i++)
            {
                var p = q * forward * (span * ((i + .5f) / n - .5f));
                s.Box(p + down * .21f, new Vector3(width,.42f,length / n - .01f), i % 2 == 0 ? Stone : Ash);
                s.Box(p + forward * (length / n * .4f), new Vector3(width,.018f,.05f), Bronze);
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var edge = right * sign * (width / 2 - .1f);
                s.Solid(edge + up * 1.35f, new Vector3(.25f, 2.7f, span), pitch);
                for (int k = 0; k < 3; k++)
                    s.Box(edge + up * (.12f + k * .44f), new Vector3(.22f,.15f,span), k == 2 ? Gold : Iron, pitch: pitch);
                for (int k = 0; k <= 6; k++)
                {
                    var p = edge + q * forward * (span * (k / 6f - .5f));
                    s.Pillar(p - up * .3f,.18f,.14f,1.45f,Bronze);
                    s.Pillar(p + up * 1.15f,.17f,.01f,.25f,Rune);
                }
            }
            s.FinishMesh();
        }

        public static readonly Vector3[] Vendors =
        {
            new(-6,0,1), new(6,0,1), new(-7,0,7), new(7,0,7)
        };

        void Market()
        {
            var s = Batch("Emberhold • Citadel", zero);
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0, i * 90, 0);
                for (int j = -2; j <= 2; j++)
                {
                    var p = q * new Vector3(j * 7, 0, 21);
                    float h = j == 0 ? 18 : rng.Range(8, 15);
                    s.Pillar(p, 3.4f, 2.8f, h, Wall);
                    for (int k = -1; k <= 1; k++)
                    {
                        float yaw = i * 90 + k * 45;
                        var line = Quaternion.Euler(0,yaw,0) * back;
                        var pos = p + up * (h * .55f) + line * 2.95f;
                        s.Box(pos,new Vector3(1.04f,h * .65f,.39f),Basalt,yaw);
                        s.Box(pos + line * .22f,new Vector3(.42f,h * .47f,.13f),Cloth,yaw);
                        s.Box(pos + line * .31f,new Vector3(.58f,.58f,.14f),Gold,yaw,45);
                    }
                    s.Pillar(p + up * h, 3.45f, .08f, h * .7f, Cloth);
                    s.Pillar(p + up * h * 1.7f, .2f, .01f, 2, Gold);
                    for (int k = 0; k < 3; k++)
                    {
                        s.Pillar(p + up * (h - 1 + k * .45f),2.97f,3.15f,.23f,k == 1 ? Gold : Basalt);
                        for (int b = -1; b <= 1; b++)
                        {
                            var angle = i * 90 + b * 45;
                            var normal = Quaternion.Euler(0, angle, 0) * back;
                            var window = p + normal * 2.9f + up * (h - 3.6f + k * .92f);
                            s.Box(window,new Vector3(.6f, .68f,.16f),Glass,angle);
                        }
                    }
                }
            }

            for (int sign = -1; sign <= 1; sign += 2)
            {
                var p = new Vector3(sign * 4,0,12);
                Column(s,p,9);
                s.Pillar(p + up * 9,1.2f,.02f,3,Gold);
                s.Box(p + back * .71f + up * 6, new Vector3(1.66f,5,.13f),Cloth);
                s.Box(p + back * .8f + up * 6,new Vector3(.92f,.92f,.13f),Gold,0,45);
                s.Box(p + back * .9f + up * 6,new Vector3(.54f,.54f,.13f),Flame,0,45);
                s.Box(p + back * .8f + up * 4,new Vector3(1.6f,.15f,.13f),Gold);
                foreach (float z in new[] { -2f, 5f, 9f })
                {
                    var torch = new Vector3(sign * 3.9f,0,z);
                    Fire(s,torch,false);
                    s.Solid(torch + up * .65f,new Vector3(.7f,1.3f,.7f));
                }
            }
            s.FinishMesh();
            for (int i = 0; i < Vendors.Length; i++)
            {
                var vendor = Vendors[i];
                float yaw = vendor.x < 0 ? 125 : -125;
                var stall = Batch("Silk pavilion", vendor, yaw);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    var p = new Vector3(sign * 1.95f,0,-1);
                    stall.Pillar(p,.14f,.1f,3.75f,Wood);
                    stall.Pillar(p + up * 3.75f,.17f,.02f,.5f,Gold);
                    stall.Box(p + forward * 1.2f + up * 2.6f,new Vector3(.44f,.64f,.44f), Glass,45);
                    stall.Pillar(p + forward * 1.2f + up * 2.92f,.42f,.1f,.24f,Bronze,6);
                    stall.Solid(p + up * 1.75f,new Vector3(.26f,3.5f,.26f));
                }
                for (int j = -4; j <= 4; j++)
                {
                    var stripe = j % 2 == 0 ? (i % 2 == 0 ? Banner : Stone) : Cloth;
                    stall.Box(new Vector3(j * .49f,3.4f,-.55f),new Vector3(.49f,.11f,2.65f),stripe,pitch:15);
                    stall.Box(new Vector3(j * .49f,2.97f,.7f),new Vector3(.47f,.36f,.1f),stripe);
                    stall.Box(new Vector3(j * .49f,2.79f,.7f),new Vector3(.33f,.33f,.14f),Gold,tilt:45);
                }
                stall.Box(new Vector3(0,.558f,-1.15f),new Vector3(3.9f,1.084f,.95f),Wood);
                stall.Box(new Vector3(0,1.1f,-1.15f),new Vector3(4.2f,.13f,1.16f),Oak);
                stall.Solid(new Vector3(0,.58f,-1.15f),new Vector3(4,1.16f,1));
                for (int j = -3; j <= 3; j++)
                {
                    var p = new Vector3(j * .48f,1.17f,-1);
                    stall.Pillar(p,.17f,.12f,.36f,j % 2 == 0 ? Bronze : Gold);
                    stall.Pillar(p + up * .36f,.13f,.01f,rng.NextFloat() * .45f + .1f,i == 0 ? Flame : Rune);
                }
                stall.FinishMesh();
            }
        }
    }
}
