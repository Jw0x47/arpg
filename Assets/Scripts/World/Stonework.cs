using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    internal enum Finish
    {
        Abyss, Basalt, Wall, Stone, Paver, Ash, Mortar, Bronze, Gold, Wood, Oak,
        Cloth, Banner, Iron, Snow, Skin, Pool, Rune, Flame, Heart, Glass, Coal,
        White, Blue, Yellow, Orange, Green, Crimson, Scarlet, Violet, Cyan
    }

    // A single atlas shared by architecture, animated objects and loot. The last
    // rows have an emission mask so the scene still reads with vertex lights only.
    internal sealed class WorldPalette
    {
        public readonly Material Material, HaloMaterial;
        public readonly Color Fog, Sun, Ambient;
        readonly Texture2D albedo;
        readonly List<Mesh> meshes = new();

        public WorldPalette(ActId act, VaultTheme? biome = null)
        {
            var theme = act switch
            {
                ActId.SunkenCatacombs => "172935 384452 53636a 23585b 298980 13575a 35ffce",
                ActId.FrostspireBastion => "314765 50698b 829cb0 193476 477ed8 2b70b4 83faff",
                ActId.CinderforgeCaldera => "481f22 473c47 64505a 6e1122 cb4721 ea3307 ff9a24",
                ActId.AstralRift => "241a49 3b335b 635d8c 421984 b93ccd 7024d2 ff81ef",
                _ => "303349 494859 776876 801e2b c14333 144548 2bf5ea"
            };
            // Fog, wall, stone, cloth, banner, pool, rune, paver, ash, key light, ambient.
            theme = biome switch
            {
                VaultTheme.SunkenCrypts => "163439 2c4749 58807b 155145 45ae84 0e605d 35ffce 6d8279 456566 bcf5de 405962",
                VaultTheme.FrostspireCaverns => "344f73 577fad a8cce0 224baa 477ed8 2b70b4 83faff bcddeb 8298ca beeaff 576f8a",
                VaultTheme.CinderforgeFoundry => "471d1a 473a3c 68545a 6e1122 cb4721 ea3307 ff9a24 73524c 513c44 ffa575 6c4845",
                VaultTheme.VerdantOvergrowth => "394628 72743f c8a673 256238 66af37 7cbb34 dfff60 ba9768 737843 ffe399 5d663d",
                VaultTheme.AstralCitadel => "231d53 353053 66608c 412493 f4c75a 553aba ffd068 675c8e 544670 d7c6ff 514574",
                _ => theme
            };
            var t = theme.Split(' ');
            Sun = biome.HasValue ? Hex(t[9]) : Color.white;
            Ambient = biome.HasValue ? Hex(t[10]) : Color.gray;
            var flooring = biome.HasValue ? t[7]+" "+t[8] : "88818a 686675";
            Fog = Hex(t[0]);
            var colors = ("100f19 23222e " + t[1] + " " + t[2] + " " + flooring + " 353447 a66334 f8be56 4b2923 97502e "
                + t[3] + " " + t[4] + " 444554 e6f8ff ca8257 " + t[5] + " " + t[6] +
                " ff7218 fff591 ffd68a ff3817 ffffff 489aff ffdf42 ff7711 21ff88 ff113d b91d14 b643ff 36efff").Split(' ');
            const int tile = 64, width = tile * 8, height = tile * 4;
            albedo = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var paint = new Color32[width * height];
            var rng = new DeterministicRng(715);
            for (int i = 0; i < colors.Length; i++)
            {
                Color c = Hex(colors[i]);
                var finish = (Finish)i;
                float mask = finish is Finish.Gold or Finish.Bronze or Finish.Iron ? .5f :
                    finish >= Finish.Pool && finish != Finish.Scarlet ? 1 : 0;
                for (int y = 0; y < tile; y++)
                for (int x = 0; x < tile; x++)
                {
                    int index = (i / 8 * tile + y) * width + i % 8 * tile + x;
                    float grain = Mathf.PerlinNoise(x * .13f + i, y * .13f) - .5f;
                    float factor = .83f + rng.NextFloat() * .12f + grain * .32f;
                    if (i == (int)Finish.Pool) factor *= .72f + grain;
                    Color texel = c * factor;
                    texel.a = mask;
                    paint[index] = texel;
                }
            }
            albedo.SetPixels32(paint);
            albedo.Apply(false, true);
            // The player can strip Standard's emission variant when the material only exists at runtime.
            var shader = Resources.Load<Shader>("Shaders/Stonework");
            if (!shader || !shader.isSupported) shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material = new Material(shader) { mainTexture = albedo };
            var halo = Resources.Load<Shader>("Shaders/Halo");
            if (halo && halo.isSupported) HaloMaterial = new Material(halo);
        }

        static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out var result);
            return result;
        }

        public Mesh NewMesh()
        {
            var mesh = new Mesh { name = "Ashenfall stonework" };
            meshes.Add(mesh);
            return mesh;
        }

        public static void Release(Object obj)
        {
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public void Dispose()
        {
            foreach (var mesh in meshes) Release(mesh);
            Release(Material);
            if (HaloMaterial) Release(HaloMaterial);
            Release(albedo);
        }
    }

    // Geometry is accumulated in local coordinates and submitted once per room/prop.
    internal sealed class Stonework
    {
        readonly List<Vector3> points = new();
        readonly List<int> indices = new();
        readonly List<Vector2> uv = new();
        public readonly Transform Root;
        readonly WorldPalette palette;

        public Stonework(WorldPalette palette, Transform parent, string name, Vector3 position, float yaw = 0)
        {
            this.palette = palette;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            Root.localPosition = position;
            Root.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Finish f)
        {
            int n = points.Count;
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
            indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
            float u = ((int)f % 8 + .02f) / 8, v = ((int)f / 8 + .02f) / 4;
            uv.Add(new Vector2(u, v));
            uv.Add(new Vector2(u, v + .24f));
            uv.Add(new Vector2(u + .12f, v + .24f));
            uv.Add(new Vector2(u + .12f, v));
        }

        public void Box(Vector3 center, Vector3 size, Finish f, float yaw = 0, float tilt = 0, float pitch = 0)
        {
            var q = Quaternion.Euler(pitch, yaw, tilt);
            var x = q * right * (size.x * .5f);
            var y = q * up * (size.y * .5f);
            var z = q * forward * (size.z * .5f);
            void Pair(Vector3 a, Vector3 b, Vector3 normal)
            {
                var p = center - normal;
                Face(p-a-b, p-a+b, p+a+b, p+a-b, f);
                p = center + normal;
                Face(p+a-b, p+a+b, p-a+b, p-a-b, f);
            }
            Pair(x, y, z);
            Pair(z, x, y);
            Pair(y, z, x);
        }

        public void SkewBox(Vector3 start, Vector3 end, Vector3 lateral, float height)
        {
            var a = start - lateral;
            var b = end - lateral;
            var c = end + lateral;
            var d = start + lateral;
            if (Dot(Cross(b-a, c-a), up) < 0) (b,d) = (d,b);
            var drop = down * height;
            Face(a,b,c,d,Finish.White);
            Face(d+drop,c+drop,b+drop,a+drop,Finish.White);
            Side(a,b); Side(b,c); Side(c,d); Side(d,a);

            void Side(Vector3 first, Vector3 second) =>
                Face(second, first, first+drop, second+drop, Finish.White);
        }

        public void Hip(Vector3 size)
        {
            var a = new Vector3(-size.x/2, 0, -size.z/2);
            var b = new Vector3(-size.x/2, 0, size.z/2);
            var c = new Vector3(size.x/2, 0, size.z/2);
            var d = new Vector3(size.x/2, 0, -size.z/2);
            var left = new Vector3(-size.x/4, size.y, 0);
            var right = new Vector3(size.x/4, size.y, 0);
            if (size.z > size.x)
            {
                left = new Vector3(0, size.y, -size.z/4);
                right = new Vector3(0, size.y, size.z/4);
                (a,b,c,d) = (d,a,b,c);
            }
            Face(a, b, left, left, Finish.White);
            Face(b, c, right, left, Finish.White);
            Face(c, d, right, right, Finish.White);
            Face(d, a, left, right, Finish.White);
            Face(c, b, a, d, Finish.White);
        }

        public void Pillar(Vector3 foot, float radius, float top, float height, Finish f, int sides = 8)
        {
            for (int i = 0; i < sides; i++)
            {
                var a = Quaternion.Euler(0, (i - .5f) * 360 / sides, 0) * forward;
                var b = Quaternion.Euler(0, (i + .5f) * 360 / sides, 0) * forward;
                var head = foot + up * height;
                Face(foot + a * radius, foot + b * radius, head + b * top, head + a * top, f);
                Face(head, head + a * top, head + b * top, head, f);
                Face(foot, foot + b * radius, foot + a * radius, foot, f);
            }
        }

        public void Ring(Vector3 center, float radius, float thickness, float depth, Finish f, int count = 24, bool flat = false)
        {
            if (count < 3) return;
            float r0 = Mathf.Max(.005f, radius - thickness * .5f);
            float r1 = radius + thickness * .5f;
            Vector3 n = flat ? up : forward;
            Vector3 hd = n * (depth * .5f);
            Vector3 Rad(int i) => flat
                ? Quaternion.Euler(0, 360f * (i % count) / count, 0) * forward
                : Quaternion.Euler(0, 0, 360f * (i % count) / count) * up;
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) >= 0) Face(a, b, c, d, f);
                else Face(d, c, b, a, f);
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 aDir = Rad(i);
                Vector3 bDir = Rad(i + 1);
                Vector3 midDir = (aDir + bDir).normalized;
                Vector3 in0P = center + aDir * r0 + hd;
                Vector3 out0P = center + aDir * r1 + hd;
                Vector3 out1P = center + bDir * r1 + hd;
                Vector3 in1P = center + bDir * r0 + hd;
                Vector3 in0M = center + aDir * r0 - hd;
                Vector3 out0M = center + aDir * r1 - hd;
                Vector3 out1M = center + bDir * r1 - hd;
                Vector3 in1M = center + bDir * r0 - hd;
                Quad(in0P, out0P, out1P, in1P, n);
                Quad(in0M, in1M, out1M, out0M, -n);
                Quad(out0M, out1M, out1P, out0P, midDir);
                Quad(in0M, in0P, in1P, in1M, -midDir);
            }
        }

        public BoxCollider Solid(Vector3 center, Vector3 size, float pitch = 0)
        {
            var obj = Root.gameObject;
            if (pitch != 0)
            {
                obj = new GameObject("Walkable slope");
                obj.transform.SetParent(Root, false);
                obj.transform.localPosition = center;
                obj.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
                center = zero;
            }
            var box = obj.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        // All stationary halos on a prop share one draw and disappear with their parent.
        List<(Vector3 center, float radius, Color tint)> halos;
        public void Halo(Vector3 center, float radius, Color tint)
        {
            halos ??= new();
            halos.Add((center, radius, tint));
        }

        void BuildHalos()
        {
            var pos = new Vector3[4 * halos.Count];
            var corners = new List<Vector3>(pos.Length);
            var tints = new Color32[pos.Length];
            var quads = new int[pos.Length];
            float extent = 0;
            foreach (var (center, radius, tint) in halos)
            {
                extent = Mathf.Max(extent, radius);
                for (int i = 0; i < 4; i++)
                {
                    int n = corners.Count;
                    pos[n] = center;
                    tints[n] = tint;
                    quads[n] = n;
                    corners.Add(new Vector3(i == 0 || i == 3 ? -1 : 1, i < 2 ? -1 : 1, radius));
                }
            }
            var mesh = palette.NewMesh();
            mesh.vertices = pos;
            mesh.colors32 = tints;
            mesh.SetUVs(0, corners);
            mesh.SetIndices(quads, MeshTopology.Quads, 0);
            var bounds = mesh.bounds;
            bounds.Expand(2 * extent);
            mesh.bounds = bounds;
            var host = new GameObject("Inlay light");
            host.transform.SetParent(Root, false);
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = palette.HaloMaterial;
        }

        public Mesh FinishMesh(Mesh shared = null)
        {
            if (halos != null && palette.HaloMaterial) BuildHalos();
            var mesh = shared ?? palette.NewMesh();
            if (!shared)
            {
                if (points.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(points);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
            }
            Root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = Root.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = palette.Material;
            return mesh;
        }
    }
}
