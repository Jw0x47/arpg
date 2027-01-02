using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Ashenfall.Core;
using Ashenfall.Player;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ashenfall.Tests
{
    internal sealed class CoplanarOverlapScanner
    {
        readonly float planeEps, minArea;
        readonly int maxExamples;
        readonly StringBuilder examples = new();
        int violations;

        readonly struct Triangle
        {
            public readonly Vector3 A, B, C, Normal, Min, Max;
            public readonly float ProjectionReach;
            public readonly float Offset;
            public readonly MeshFilter Filter;
            public readonly int Index;

            public Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, MeshFilter filter, int index)
            {
                A = a;
                B = b;
                C = c;
                Normal = normal;
                Min = Vector3.Min(a, Vector3.Min(b, c));
                Max = Vector3.Max(a, Vector3.Max(b, c));
                // sin(acos(.998)) < .064. Bound displacement from projection onto any accepted plane.
                ProjectionReach = .064f * (Max - Min).magnitude;
                Offset = Vector3.Dot(normal, a);
                Filter = filter;
                Index = index;
            }

            public Vector3 Center => (A + B + C) / 3;
            public PlaneBucket Bucket => new(Mathf.RoundToInt(Normal.x * 50), Mathf.RoundToInt(Normal.y * 50),
                Mathf.RoundToInt(Normal.z * 50), Mathf.RoundToInt(Offset / .002f));
        }

        readonly struct PlaneBucket : IEquatable<PlaneBucket>
        {
            public readonly int X, Y, Z, D;
            public PlaneBucket(int x, int y, int z, int d) => (X, Y, Z, D) = (x, y, z, d);
            public bool Equals(PlaneBucket other) => (X, Y, Z, D) == (other.X, other.Y, other.Z, other.D);
            public override bool Equals(object obj) => obj is PlaneBucket other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(X, Y, Z, D);
        }

        public CoplanarOverlapScanner(float planeEps = .0015f, float minArea = 1e-4f, int maxExamples = 25)
        {
            this.planeEps = planeEps;
            this.minArea = minArea;
            this.maxExamples = maxExamples;
        }

        public int Violations => violations;

        public void Scan(GameObject root)
        {
            if (!root.activeInHierarchy) return;
            var buckets = new Dictionary<PlaneBucket, List<Triangle>>();
            var triangles = new List<Triangle>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                // BatchStreet merges render geometry and disables the source renderers, so those
                // filters are never drawn and must not double-count against "Street surfaces".
                // The 2 x 2 x 2 "Sky" cube is a shader canvas, not architecture.
                if (!filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                if (filter.name == "Sky") continue;
                var points = mesh.vertices;
                for (int i = 0; i < points.Length; i++)
                    points[i] = filter.transform.TransformPoint(points[i]);

                int triangleIndex = 0;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    var topology = mesh.GetTopology(submesh);
                    if (topology != MeshTopology.Triangles && topology != MeshTopology.Quads) continue;
                    var indices = mesh.GetIndices(submesh);
                    int stride = topology == MeshTopology.Quads ? 4 : 3;
                    for (int i = 0; i < indices.Length; i += stride)
                    {
                        Add(points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
                        if (stride == 4) Add(points[indices[i]], points[indices[i + 2]], points[indices[i + 3]]);
                    }
                }

                void Add(Vector3 a, Vector3 b, Vector3 c)
                {
                    int index = triangleIndex++;
                    var cross = Vector3.Cross(b - a, c - a);
                    float length = cross.magnitude;
                    if (length < 2e-7f) return;
                    // Unity's normalized property zeros vectors below 1e-5.
                    triangles.Add(new Triangle(a, b, c, cross / length, filter, index));
                }
            }

            foreach (var triangle in triangles)
            {
                var key = triangle.Bucket;
                Vector3 n = triangle.Normal;
                var absNormal = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                var u = Vector3.Cross(Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right, n).normalized;
                var v = Vector3.Cross(n, u);
                Vector2 Project(Vector3 p)
                {
                    var local = p - triangle.A;
                    return new Vector2(Vector3.Dot(local, u), Vector3.Dot(local, v));
                }
                Vector2 a = Vector2.zero, b = Project(triangle.B), c = Project(triangle.C);
                Vector2 min = Vector2.Min(a, Vector2.Min(b, c)), max = Vector2.Max(a, Vector2.Max(b, c));

                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                for (int d = -1; d <= 1; d++)
                {
                    if (!buckets.TryGetValue(new PlaneBucket(key.X + x, key.Y + y, key.Z + z, key.D + d),
                        out var candidates)) continue;
                    foreach (var other in candidates)
                    {
                        float reach = other.ProjectionReach + planeEps;
                        if (triangle.Min.x > other.Max.x + absNormal.x * reach ||
                            triangle.Max.x < other.Min.x - absNormal.x * reach ||
                            triangle.Min.y > other.Max.y + absNormal.y * reach ||
                            triangle.Max.y < other.Min.y - absNormal.y * reach ||
                            triangle.Min.z > other.Max.z + absNormal.z * reach ||
                            triangle.Max.z < other.Min.z - absNormal.z * reach) continue;
                        if (Vector3.Dot(n, other.Normal) <= .998f) continue;
                        float delta = Mathf.Abs(Vector3.Dot(n, other.A - triangle.A));
                        if (delta >= planeEps) continue;
                        Vector2 p = Project(other.A), q = Project(other.B), r = Project(other.C);
                        Vector2 low = Vector2.Min(p, Vector2.Min(q, r)), high = Vector2.Max(p, Vector2.Max(q, r));
                        if (min.x >= high.x || low.x >= max.x || min.y >= high.y || low.y >= max.y) continue;
                        float area = OverlapArea(a, b, c, p, q, r);
                        if (area <= minArea) continue;
                        violations++;
                        if (violations <= maxExamples)
                            examples.AppendLine($"{root.name}: {Describe(triangle)} vs {Describe(other)} " +
                                $"normal {n:F5}, plane delta {delta:G6}, overlap area {area:G6}");
                    }
                }

                // Insert after checking so every pair is evaluated once and self-pairs are impossible.
                if (!buckets.TryGetValue(key, out var bucket)) buckets.Add(key, bucket = new List<Triangle>());
                bucket.Add(triangle);
            }
        }

        // Local coordinates inside the parent (a room root for batched street geometry) make
        // batched overlaps traceable to the Studio prop that produced them.
        static string Describe(Triangle t)
        {
            var parent = t.Filter.transform.parent;
            string local = parent ? $" local {parent.InverseTransformPoint(t.Center):F3}" : "";
            return $"{parent?.name}/{t.Filter.name} triangle {t.Index} at {t.Center:F5}{local}";
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static float OverlapArea(Vector2 a, Vector2 b, Vector2 c, Vector2 p, Vector2 q, Vector2 r)
        {
            // Both triangles are counterclockwise in the basis of the first normal.
            Span<Vector2> subject = stackalloc Vector2[6];
            Span<Vector2> clipped = stackalloc Vector2[6];
            Span<Vector2> boundary = stackalloc Vector2[3] { p, q, r };
            subject[0] = a;
            subject[1] = b;
            subject[2] = c;
            int count = 3;
            for (int edge = 0; edge < 3; edge++)
            {
                Vector2 start = boundary[edge], direction = boundary[(edge + 1) % 3] - start;
                int written = 0;
                Vector2 previous = subject[count - 1];
                float previousSide = Cross(direction, previous - start);
                for (int i = 0; i < count; i++)
                {
                    Vector2 current = subject[i];
                    float side = Cross(direction, current - start);
                    if ((previousSide > 0) != (side > 0) && previousSide != 0 && side != 0)
                        clipped[written++] = previous + (current - previous) * (previousSide / (previousSide - side));
                    if (side >= 0) clipped[written++] = current;
                    previous = current;
                    previousSide = side;
                }
                if (written < 3) return 0;
                var swap = subject;
                subject = clipped;
                clipped = swap;
                count = written;
            }

            float area = 0;
            for (int i = 1; i < count - 1; i++)
                area += Cross(subject[i] - subject[0], subject[i + 1] - subject[0]);
            return Mathf.Abs(area) * .5f;
        }

        public void AssertClean()
        {
            TestContext.WriteLine($"Total coplanar overlaps: {violations}");
            Assert.That(violations, Is.Zero, $"Total coplanar overlaps: {violations}\n{examples}");
        }
    }

    public sealed class ZFightingAuditTests
    {
        // Use the existing builders through reflection to keep game-internal types out of public APIs.
        static Type Builder(Type anchor, string name) => anchor.Assembly.GetType(anchor.Namespace + "." + name, true);
        static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name).Invoke(target, args);

        [Test]
        public void ZeroCoplanarOverlapsAcrossAllArmoryHandsAndWeapons()
        {
            var scanner = new CoplanarOverlapScanner(.0004f, 2e-6f);
            var forge = Activator.CreateInstance(Builder(typeof(FirstPersonMotor), "Armory"));
            try
            {
                void Audit(string name, Action<Transform> build)
                {
                    var root = new GameObject(name);
                    try { build(root.transform); scanner.Scan(root); }
                    finally { Object.DestroyImmediate(root); }
                }

                foreach (int sign in new[] { -1, 1 })
                    Audit($"Hand {sign}", root => Call(forge, "Hand", root, sign, new List<Transform>()));
                foreach (WeaponType weapon in Enum.GetValues(typeof(WeaponType)))
                    if (weapon != WeaponType.None) Audit(weapon.ToString(), root => Call(forge, "Weapon", root, weapon));
            }
            finally { Call(forge, "Dispose"); }
            scanner.AssertClean();
        }

        [Test]
        public void ZeroCoplanarOverlapsAcrossAllSculptedProps()
        {
            var scanner = new CoplanarOverlapScanner();
            var palette = Activator.CreateInstance(Builder(typeof(WorldRuntime), "WorldPalette"), ActId.Sanctuary, null);
            var stonework = Builder(typeof(WorldRuntime), "Stonework");
            var sculpture = Builder(typeof(WorldRuntime), "WorldSculpture");
            try
            {
                void Audit(string method, params object[] args)
                {
                    string name = $"{method}({string.Join(", ", args)})";
                    var root = new GameObject(name);
                    try
                    {
                        var batch = Activator.CreateInstance(stonework, palette, root.transform, name, Vector3.zero, 0f);
                        var arguments = new object[args.Length + 1];
                        arguments[0] = batch;
                        args.CopyTo(arguments, 1);
                        sculpture.GetMethod(method).Invoke(null, arguments);
                        Call(batch, "FinishMesh", (object)null);
                        scanner.Scan(root);
                    }
                    finally { Object.DestroyImmediate(root); }
                }

                foreach (VaultChestKind kind in Enum.GetValues(typeof(VaultChestKind))) Audit("Reliquary", kind);
                foreach (bool variant in new[] { false, true })
                {
                    Audit("Chest", variant);
                    Audit("Cage", variant);
                    Audit("Portal", variant);
                }
                Audit("Pad");
                Audit("SkullDoor");
                Audit("Table");
                Audit("Vendor", Enum.Parse(Builder(typeof(WorldRuntime), "Finish"), "Cloth"));
                foreach (ShrineType type in Enum.GetValues(typeof(ShrineType))) Audit("Shrine", type);
                foreach (var type in new[] { TargetKind.Dummy, TargetKind.SecretWall, TargetKind.Crate, TargetKind.Urn })
                    Audit("Target", type);
                foreach (var kind in new[] { VaultInteractionKind.Monolith, VaultInteractionKind.Brazier,
                    VaultInteractionKind.Hourglass, VaultInteractionKind.ScavengerAltar, VaultInteractionKind.Lodestone,
                    VaultInteractionKind.PatronAltar, VaultInteractionKind.CoinPile, VaultInteractionKind.VaultOre })
                    Audit("Relic", kind, PatronId.Ember);
                foreach (Rarity rarity in Enum.GetValues(typeof(Rarity))) Audit("Beam", rarity);
            }
            finally { Call(palette, "Dispose"); }
            scanner.AssertClean();
        }

        [Test]
        public void ZeroCoplanarOverlapsAcrossSanctuaryAndAllVaultArchitectures()
        {
            var scanner = new CoplanarOverlapScanner();
            void Audit(DungeonLayoutData layout, string name)
            {
                var world = WorldRuntime.Build(layout, new GameEventBus(), new WorldHooks());
                try { world.name = name; scanner.Scan(world.gameObject); }
                finally { world.Clear(); }
            }

            Audit(DungeonGenerator3D.Generate(ActId.Sanctuary, 1, 732), "Sanctuary");

            // Two layouts exercise both chamber heights and open/closed north boundaries.
            foreach (float chamberY in new[] { -6f, 13f })
            {
                var vault = new DungeonLayoutData { Act = ActId.AstralRift, IsVault = true, Seed = 732,
                    Theme = chamberY < 0 ? VaultTheme.SunkenCrypts : VaultTheme.CinderforgeFoundry };
                void Room(VaultRoomTier tier, VaultRoomTemplate template)
                {
                    int i = vault.Rooms.Count;
                    // Swap which edges are open in the elevated chamber layout.
                    bool eastFirst = chamberY < 0;
                    var grid = eastFirst ? new Vector2Int((i + 1) / 2, i / 2) : new Vector2Int(i / 2, (i + 1) / 2);
                    var room = new RoomData {
                        Type = tier == VaultRoomTier.Entry ? RoomType.Entrance :
                            tier == VaultRoomTier.Boss ? RoomType.Boss : RoomType.Hall,
                        Tier = tier, Template = template, GridCoord = grid, Size = new Vector3(40, 24, 40),
                        Center = new Vector3(grid.x * 56, 0, grid.y * 56)
                    };
                    if (i > 0)
                    {
                        var previous = vault.Rooms[i - 1];
                        bool east = (i % 2 != 0) == eastFirst;
                        var direction = east ? Vector3.right : Vector3.forward;
                        previous.CompassExits |= east ? CompassDirection.East : CompassDirection.North;
                        room.CompassExits |= east ? CompassDirection.West : CompassDirection.South;
                        vault.Connections.Add(new RoomConnection { From = i - 1, To = i, Type = ConnectionType.Passage,
                            Start = previous.Center + direction * 20, End = room.Center - direction * 20 });
                    }
                    vault.Rooms.Add(room);
                    if (tier != VaultRoomTier.Entry && tier != VaultRoomTier.Boss)
                    {
                        var threshold = room.Center + new Vector3(10, chamberY, 20);
                        vault.DungeonDoors.Add(new DungeonDoorData { RoomIndex = i, Position = threshold,
                            ChamberCenter = threshold + Vector3.forward * 6 });
                    }
                }

                Room(VaultRoomTier.Entry, VaultRoomTemplate.SunkenCistern);
                foreach (VaultRoomTemplate template in Enum.GetValues(typeof(VaultRoomTemplate)))
                    Room(template >= VaultRoomTemplate.SkyForgeOmega ? VaultRoomTier.Omega :
                        template >= VaultRoomTemplate.ForgeFoundry ? VaultRoomTier.Challenge : VaultRoomTier.Common, template);
                Room(VaultRoomTier.Boss, VaultRoomTemplate.CitadelAmphitheater);
                Audit(vault, $"Vault chambers y={chamberY}");
            }
            Audit(DungeonGenerator3D.GenerateVault(732), "Populated vault");
            scanner.AssertClean();
        }

        // ---- Harvest streets --------------------------------------------------------------------
        static string Bracketed(string json, string key)
        {
            int start = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, key);
            start = json.IndexOf('[', start);
            int depth = 0;
            bool quoted = false;
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"' && json[i - 1] != '\\') quoted = !quoted;
                if (quoted) continue;
                if (c == '[') depth++;
                else if (c == ']' && --depth == 0) return json.Substring(start, i - start + 1);
            }
            throw new FormatException(key);
        }

        static HarvestDesign SavedHarvest(out string text)
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.NotNull(asset);
            text = asset.text;
            Assert.True(HarvestDesign.TryParse(text, out var design, out var error), error);
            return design;
        }

        static void AuditHarvest(CoplanarOverlapScanner scanner, HarvestDesign design, string name)
        {
            var layout = design.CreateLayout(design.Seed);
            var world = WorldRuntime.BuildHarvest(design, layout, new GameEventBus(), new WorldHooks(), _ => null);
            try { world.name = name; scanner.Scan(world.gameObject); }
            finally { world.Clear(); }
        }

        [Test]
        public void ZeroCoplanarOverlapsAcrossAllHarvestBuildingTemplates()
        {
            var saved = SavedHarvest(out string text);
            var library = typeof(HarvestDesign).GetField("Data", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(saved);
            var ids = new List<string>();
            foreach (var building in (Array)library.GetType().GetField("buildings").GetValue(library))
                ids.Add((string)building.GetType().GetField("id").GetValue(building));
            Assert.GreaterOrEqual(ids.Count, 28, "Expected the 28–30 Harvest building templates.");
            string palette = Bracketed(text, "palette"), buildings = Bracketed(text, "buildings");
            var scanner = new CoplanarOverlapScanner(.0015f, 1e-4f, 3000);
            foreach (string id in ids)
            {
                // Four instances at all lot rotations, spaced so the footprints never touch.
                var lots = new StringBuilder();
                var spots = new[] { (-12f, -12f, 0), (12f, -12f, 90), (-12f, 12f, 180), (12f, 12f, 270) };
                for (int i = 0; i < spots.Length; i++)
                    lots.Append($"{(i > 0 ? "," : "")}{{\"id\":\"t{i}\",\"x\":{spots[i].Item1},\"z\":{spots[i].Item2},\"yaw\":{spots[i].Item3},\"pool\":[\"{id}\"]}}");
                string json = "{\"version\":1,\"id\":\"harvest\",\"name\":\"Harvest\",\"start\":\"lab\",\"seed\":1," +
                    $"\"palette\":{palette},\"buildings\":{buildings},\"rooms\":[{{\"id\":\"lab\",\"name\":\"Template lab\",\"kind\":\"plaza\"," +
                    "\"ground\":\"pavement\",\"width\":48,\"depth\":48,\"budget\":512,\"exits\":[],\"objects\":[" +
                    "{\"id\":\"lab_spawn\",\"kind\":\"spawn\",\"x\":0,\"y\":0,\"z\":0,\"w\":1,\"h\":1.8,\"d\":1,\"yaw\":0,\"material\":\"teal\"}]," +
                    $"\"lots\":[{lots}]}}]}}";
                Assert.True(HarvestDesign.TryParse(json, out var lab, out var error), id + ": " + error);
                var placed = lab.ForSeed(2);
                int before = scanner.Violations;
                AuditHarvest(scanner, placed, "Template " + id);
                TestContext.WriteLine($"{id}: {scanner.Violations - before} overlaps");
            }
            scanner.AssertClean();
        }

        [Test]
        public void ZeroCoplanarOverlapsAcrossMultiSeedHarvestWorlds()
        {
            var saved = SavedHarvest(out _);
            var scanner = new CoplanarOverlapScanner(.0015f, 1e-4f, 3000);
            foreach (int seed in new[] { 1, 2, 42, 719, 104729 })
            {
                int before = scanner.Violations;
                AuditHarvest(scanner, saved.ForSeed(seed), $"Harvest seed {seed}");
                TestContext.WriteLine($"seed {seed}: {scanner.Violations - before} overlaps");
            }
            scanner.AssertClean();
        }
    }
}
