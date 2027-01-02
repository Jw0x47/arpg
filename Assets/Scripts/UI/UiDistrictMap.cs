using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.UI
{
    public sealed partial class AshenfallUI
    {
        const int GeoW = 796, GeoH = 528, FogCols = 199, FogRows = 132;
        static readonly Rect GeoRect = new(60, 96, GeoW, GeoH);
        const float GroundScoutRadius = 24f, MidScoutRadius = 40f, RooftopScoutRadius = 64f;

        // A route follows actual reciprocal connectors. A straight arrow in the overgrown
        // ruins would send players over a perimeter wall or parapet.
        sealed class RouteChart
        {
            public readonly DungeonLayoutData Layout;
            public readonly int Home;
            public readonly int[] Next;
            public readonly Vector3[] Mouth;
            public readonly bool[] OnRoute, Beacons, Keepers;
            public readonly List<int>[] Adj;
            public int Here { get; private set; } = -1;
            public int Hops { get; private set; }

            public RouteChart(DungeonLayoutData layout, Vector3 bank)
            {
                Layout = layout;
                int n = layout.Rooms.Count;
                Mouth = new Vector3[n];
                Next = new int[n];
                OnRoute = new bool[n];
                Beacons = new bool[n];
                Keepers = new bool[n];
                Adj = new List<int>[n];
                for (int i = 0; i < n; i++) Adj[i] = new List<int>(4);
                Array.Fill(Next, -1);
                Home = Nearest(bank);
                Next[Home] = Home;
                Mouth[Home] = bank;
                foreach (var link in layout.Connections)
                {
                    if ((uint)link.From < (uint)n && (uint)link.To < (uint)n)
                    {
                        Adj[link.From].Add(link.To);
                        Adj[link.To].Add(link.From);
                    }
                }
                var queue = new Queue<int>();
                queue.Enqueue(Home);
                while (queue.Count > 0)
                {
                    int from = queue.Dequeue();
                    foreach (var link in layout.Connections)
                    {
                        int to = link.From == from ? link.To : link.To == from ? link.From : -1;
                        if (to < 0 || Next[to] >= 0) continue;
                        Next[to] = from;
                        Mouth[to] = link.From == to ? link.Start : link.End;
                        queue.Enqueue(to);
                    }
                }
            }

            public int Nearest(Vector3 position)
            {
                float distance = float.PositiveInfinity;
                int nearest = 0;
                for (int i = 0; i < Layout.Rooms.Count; i++)
                {
                    var r = Layout.Rooms[i];
                    Vector3 v = position - r.Center;
                    float dx = Mathf.Max(0, Mathf.Abs(v.x) - r.Size.x * .5f);
                    float dz = Mathf.Max(0, Mathf.Abs(v.z) - r.Size.z * .5f);
                    float sq = dx * dx + dz * dz;
                    if (sq < distance) { distance = sq; nearest = i; }
                }
                return nearest;
            }

            public void Landmarks(List<UiMarker> markers)
            {
                Array.Clear(Beacons, 0, Beacons.Length);
                Array.Clear(Keepers, 0, Keepers.Length);
                foreach (var m in markers)
                {
                    if (m.Symbol == MapSymbol.Waypoint) Beacons[Nearest(m.Position)] = true;
                    if (m.Symbol == MapSymbol.Boss) Keepers[Nearest(m.Position)] = true;
                }
            }

            public void Locate(Vector3 player)
            {
                int tile = Nearest(player);
                if (Here == tile) return;
                Here = tile;
                Array.Clear(OnRoute, 0, OnRoute.Length);
                Hops = 0;
                for (int i = tile; i >= 0 && !OnRoute[i]; i = Next[i])
                {
                    OnRoute[i] = true;
                    if (i != Home) Hops++;
                }
            }

            // Shortest connector path from `from` to any target room index in `targets`.
            public int[] ShortestPath(int from, List<int> targets)
            {
                if (targets == null || targets.Count == 0 || (uint)from >= (uint)Layout.Rooms.Count)
                    return Array.Empty<int>();
                var targetSet = new HashSet<int>(targets);
                if (targetSet.Contains(from)) return new[] { from };
                int n = Layout.Rooms.Count;
                var prev = new int[n];
                Array.Fill(prev, -1);
                prev[from] = from;
                var queue = new Queue<int>();
                queue.Enqueue(from);
                int hit = -1;
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    foreach (int nxt in Adj[cur])
                    {
                        if (prev[nxt] >= 0) continue;
                        prev[nxt] = cur;
                        if (targetSet.Contains(nxt)) { hit = nxt; break; }
                        queue.Enqueue(nxt);
                    }
                    if (hit >= 0) break;
                }
                if (hit < 0) return Array.Empty<int>();
                var path = new List<int>();
                for (int c = hit; c != from; c = prev[c]) path.Add(c);
                path.Add(from);
                path.Reverse();
                return path.ToArray();
            }
        }

        sealed class WildernessCartography : IDisposable
        {
            public readonly DungeonLayoutData Layout;
            public readonly int Seed;
            public readonly Vector2 Origin;
            public readonly float Scale;
            public readonly Color32[] BasePixels = new Color32[GeoW * GeoH];
            readonly Color32[] composite = new Color32[GeoW * GeoH];
            readonly byte[] fog = new byte[FogCols * FogRows];
            readonly bool[] insideRoom = new bool[FogCols * FogRows];
            readonly int insideCount;
            Texture2D texture;
            bool dirty = true;
            Vector3 lastPos = new(float.NaN, 0, 0);
            float lastRadius;
            public float ExploredFraction { get; private set; }
            public float CurrentRadius { get; private set; } = GroundScoutRadius;
            static readonly Color32 FogColor = new(13, 18, 22, 255);
            static readonly Color32 ForestBackdrop = new(21, 31, 25, 255);

            public WildernessCartography(DungeonLayoutData layout, HarvestDesign harvest, Vector3 safeHaven)
            {
                Layout = layout;
                Seed = layout.Seed;
                Bounds bounds = new(layout.Rooms[0].Center, Vector3.one);
                foreach (var room in layout.Rooms)
                    bounds.Encapsulate(new Bounds(room.Center, new Vector3(room.Size.x, 1f, room.Size.z)));
                bounds.Expand(new Vector3(28f, 0f, 28f));
                Origin = new Vector2(bounds.center.x, bounds.center.z);
                Scale = Mathf.Min((GeoW - 24f) / bounds.size.x, (GeoH - 24f) / bounds.size.z);

                // Backdrop with subtle grain and 20 m surveyor grid.
                for (int py = 0; py < GeoH; py++)
                for (int px = 0; px < GeoW; px++)
                {
                    int idx = (GeoH - 1 - py) * GeoW + px;
                    Vector2 w = PixelToWorld(px + .5f, py + .5f);
                    int grain = (((px * 73856093) ^ (py * 19349663)) & 7) - 3;
                    Color32 c = new(
                        (byte)Mathf.Clamp(ForestBackdrop.r + grain, 0, 255),
                        (byte)Mathf.Clamp(ForestBackdrop.g + grain, 0, 255),
                        (byte)Mathf.Clamp(ForestBackdrop.b + grain, 0, 255), 255);
                    if (Mathf.Abs(Mathf.Repeat(w.x + 1000f, 20f)) < 1f / Scale ||
                        Mathf.Abs(Mathf.Repeat(w.y + 1000f, 20f)) < 1f / Scale)
                        c = new Color32(28, 40, 32, 255);
                    BasePixels[idx] = c;
                }

                // Connected causeways & stepped stairs.
                foreach (var link in layout.Connections)
                {
                    Vector2 a = WorldToPixel(link.Start), b = WorldToPixel(link.End), ab = b - a;
                    float len = ab.magnitude;
                    float halfW = Mathf.Max(2f, link.PassageWidth * .5f * Scale);
                    PaintBox((a + b) * .5f, new Vector2(len * .5f + 1.5f, halfW), Mathf.Atan2(ab.y, ab.x),
                        new Color32(138, 130, 112, 255), new Color32(72, 68, 58, 255), 1f);
                    if (Mathf.Abs(link.Start.y - link.End.y) > .5f)
                    {
                        int steps = Mathf.Max(3, Mathf.RoundToInt(len / 3.5f));
                        Vector2 dir = len > 1e-4f ? ab / len : Vector2.right;
                        Vector2 perp = new(-dir.y, dir.x);
                        for (int s = 1; s < steps; s++)
                        {
                            Vector2 p = a + dir * (len * s / steps);
                            PaintBox(p, new Vector2(.7f, halfW - 1f), Mathf.Atan2(perp.y, perp.x),
                                new Color32(74, 67, 56, 255), default, 0f);
                        }
                    }
                }

                // Room ground slabs shaded subtly by elevation.
                for (int r = 0; r < layout.Rooms.Count; r++)
                {
                    var room = layout.Rooms[r];
                    Color32 raw = harvest != null ? harvest.RoomGroundColor(r) : new Color32(124, 134, 108, 255);
                    float elevFactor = Mathf.Lerp(.68f, 1.02f, Mathf.Clamp01((room.Center.y + 3.12f) / 12.48f));
                    Color32 fill = ScaleColor(raw, elevFactor);
                    Color32 edge = ScaleColor(raw, elevFactor * .58f);
                    Vector2 c = WorldToPixel(room.Center);
                    Vector2 half = new(room.Size.x * .5f * Scale, room.Size.z * .5f * Scale);
                    PaintBox(c, half, 0f, fill, edge, 1.3f);
                }

                // World shapes: cracked slabs, pits/water, solid walls/skybridges, boulders, buildings, tree canopies.
                if (harvest != null)
                {
                    var shapes = harvest.BuildMapShapes();
                    for (int pass = 0; pass <= 5; pass++)
                    {
                        byte target = pass switch { 0 => 0, 1 => 1, 2 => 3, 3 => 5, 4 => 2, _ => 4 };
                        foreach (var s in shapes)
                        {
                            if (s.Kind != target) continue;
                            Vector2 c = WorldToPixel(s.Center);
                            Vector2 half = new(s.Size.x * .5f * Scale, s.Size.y * .5f * Scale);
                            float angle = s.Yaw * Mathf.Deg2Rad;
                            switch (s.Kind)
                            {
                                case 0:
                                    PaintBox(c, half, angle, Blend(s.Fill, new Color32(138, 130, 114, 255), .2f), default, 0f);
                                    break;
                                case 1:
                                    PaintBox(c, half, angle, new Color32(34, 128, 136, 255), new Color32(62, 166, 172, 255), 1.1f);
                                    break;
                                case 2:
                                    PaintBox(c, half, angle, ScaleColor(s.Fill, .95f), new Color32(18, 22, 28, 255), 1.2f);
                                    break;
                                case 3:
                                    PaintBox(c, half, angle, ScaleColor(s.Fill, .82f), new Color32(28, 28, 30, 255), .7f);
                                    break;
                                case 4:
                                    PaintCircle(c, Mathf.Max(2f, Mathf.Max(half.x, half.y) * .95f),
                                        ScaleColor(s.Fill, .88f), ScaleColor(s.Fill, .5f));
                                    break;
                                case 5:
                                    PaintCircle(c, Mathf.Max(1.4f, Mathf.Max(half.x, half.y)),
                                        ScaleColor(s.Fill, .76f), new Color32(28, 32, 28, 255));
                                    break;
                            }
                        }
                    }
                }

                // Mark cells inside playable rooms for accurate "% charted".
                for (int cy = 0; cy < FogRows; cy++)
                for (int cx = 0; cx < FogCols; cx++)
                {
                    Vector2 w = PixelToWorld((cx + .5f) * 4f, (cy + .5f) * 4f);
                    bool inside = false;
                    for (int r = 0; r < layout.Rooms.Count; r++)
                    {
                        var room = layout.Rooms[r];
                        if (Mathf.Abs(w.x - room.Center.x) <= room.Size.x * .5f &&
                            Mathf.Abs(w.y - room.Center.z) <= room.Size.z * .5f)
                        {
                            inside = true;
                            break;
                        }
                    }
                    if (inside)
                    {
                        insideRoom[cy * FogCols + cx] = true;
                        insideCount++;
                    }
                }

                // Pre-reveal the Safe Haven refuge.
                Reveal(safeHaven, 28f);
                dirty = true;
            }

            public Vector2 WorldToPixel(Vector3 w) =>
                new(GeoW * .5f + (w.x - Origin.x) * Scale, GeoH * .5f - (w.z - Origin.y) * Scale);

            public Vector2 PixelToWorld(float px, float py) =>
                new(Origin.x + (px - GeoW * .5f) / Scale, Origin.y - (py - GeoH * .5f) / Scale);

            public void Update(Vector3 eye, float radius)
            {
                CurrentRadius = radius;
                if (!float.IsNaN(lastPos.x) && (eye - lastPos).sqrMagnitude < .25f && Mathf.Abs(radius - lastRadius) < .1f)
                    return;
                lastPos = eye;
                lastRadius = radius;
                Reveal(eye, radius);
            }

            void Reveal(Vector3 worldPos, float radius)
            {
                Vector2 p = WorldToPixel(worldPos);
                float cellRadius = radius * Scale / 4f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x / 4f - cellRadius - 1f));
                int x1 = Mathf.Min(FogCols - 1, Mathf.CeilToInt(p.x / 4f + cellRadius + 1f));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y / 4f - cellRadius - 1f));
                int y1 = Mathf.Min(FogRows - 1, Mathf.CeilToInt(p.y / 4f + cellRadius + 1f));
                bool changed = false;
                for (int cy = y0; cy <= y1; cy++)
                for (int cx = x0; cx <= x1; cx++)
                {
                    Vector2 w = PixelToWorld((cx + .5f) * 4f, (cy + .5f) * 4f);
                    float dist = Vector2.Distance(w, new Vector2(worldPos.x, worldPos.z));
                    if (dist > radius) continue;
                    float f = dist <= radius - 5f ? 1f : Mathf.Clamp01((radius - dist) / 5f);
                    byte v = (byte)Mathf.RoundToInt(f * 255f);
                    int idx = cy * FogCols + cx;
                    if (v > fog[idx]) { fog[idx] = v; changed = true; }
                }
                if (!changed) return;
                dirty = true;
                int seen = 0;
                for (int i = 0; i < fog.Length; i++)
                    if (insideRoom[i] && fog[i] >= 96) seen++;
                ExploredFraction = insideCount > 0 ? (float)seen / insideCount : 0f;
            }

            public bool IsRevealed(Vector3 worldPos)
            {
                Vector2 p = WorldToPixel(worldPos);
                int cx = Mathf.FloorToInt(p.x / 4f), cy = Mathf.FloorToInt(p.y / 4f);
                if ((uint)cx >= FogCols || (uint)cy >= FogRows) return false;
                return fog[cy * FogCols + cx] >= 96;
            }

            float SampleFogBilinear(float fx, float fy)
            {
                fx = Mathf.Clamp(fx - .5f, 0f, FogCols - 1.001f);
                fy = Mathf.Clamp(fy - .5f, 0f, FogRows - 1.001f);
                int x0 = (int)fx, y0 = (int)fy;
                int x1 = Mathf.Min(FogCols - 1, x0 + 1), y1 = Mathf.Min(FogRows - 1, y0 + 1);
                float tx = fx - x0, ty = fy - y0;
                float a = Mathf.Lerp(fog[y0 * FogCols + x0], fog[y0 * FogCols + x1], tx);
                float b = Mathf.Lerp(fog[y1 * FogCols + x0], fog[y1 * FogCols + x1], tx);
                return Mathf.Lerp(a, b, ty) / 255f;
            }

            public Color32 SampleColor(float wx, float wz)
            {
                float px = GeoW * .5f + (wx - Origin.x) * Scale;
                float py = GeoH * .5f - (wz - Origin.y) * Scale;
                int ix = Mathf.FloorToInt(px), iy = Mathf.FloorToInt(py);
                if ((uint)ix >= GeoW || (uint)iy >= GeoH) return FogColor;
                float f = SampleFogBilinear(px * .25f, py * .25f);
                if (f <= .004f) return FogColor;
                Color32 baseC = BasePixels[(GeoH - 1 - iy) * GeoW + ix];
                return f >= .996f ? baseC : Color32.Lerp(FogColor, baseC, f);
            }

            public Texture2D Upload()
            {
                texture ??= new Texture2D(GeoW, GeoH, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                if (!dirty) return texture;
                dirty = false;
                for (int py = 0; py < GeoH; py++)
                {
                    int rowBase = (GeoH - 1 - py) * GeoW;
                    float fy = (py + .5f) * .25f;
                    for (int px = 0; px < GeoW; px++)
                    {
                        float f = SampleFogBilinear((px + .5f) * .25f, fy);
                        int idx = rowBase + px;
                        composite[idx] = f <= .004f ? FogColor :
                            f >= .996f ? BasePixels[idx] :
                            Color32.Lerp(FogColor, BasePixels[idx], f);
                    }
                }
                texture.SetPixels32(composite);
                texture.Apply(false);
                return texture;
            }

            public void Dispose()
            {
                if (texture) UnityEngine.Object.Destroy(texture);
            }

            static Color32 ScaleColor(Color32 c, float s) => new(
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * s), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * s), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * s), 0, 255), 255);

            static Color32 Blend(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);

            void PaintBox(Vector2 center, Vector2 half, float angle, Color32 fill, Color32 edge, float border)
            {
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                float dx = Mathf.Abs(half.x * c) + Mathf.Abs(half.y * s) + 1f;
                float dy = Mathf.Abs(half.y * c) + Mathf.Abs(half.x * s) + 1f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(center.x - dx)), x1 = Mathf.Min(GeoW, Mathf.CeilToInt(center.x + dx));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(center.y - dy)), y1 = Mathf.Min(GeoH, Mathf.CeilToInt(center.y + dy));
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    float u = x + .5f - center.x, v = y + .5f - center.y;
                    float cov = .5f + Mathf.Min(half.x - Mathf.Abs(u * c + v * s), half.y - Mathf.Abs(v * c - u * s));
                    if (cov <= 0f) continue;
                    Color32 col = border <= 0f || cov >= border + 1f ? fill :
                        cov <= border ? edge : Color32.Lerp(edge, fill, cov - border);
                    int idx = (GeoH - 1 - y) * GeoW + x;
                    BasePixels[idx] = cov >= 1f ? col : Color32.Lerp(BasePixels[idx], col, Mathf.Clamp01(cov));
                }
            }

            void PaintCircle(Vector2 center, float radius, Color32 fill, Color32 edge)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(center.x - radius - 1f));
                int x1 = Mathf.Min(GeoW, Mathf.CeilToInt(center.x + radius + 1f));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(center.y - radius - 1f));
                int y1 = Mathf.Min(GeoH, Mathf.CeilToInt(center.y + radius + 1f));
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    float d = Mathf.Sqrt((x + .5f - center.x) * (x + .5f - center.x) +
                                         (y + .5f - center.y) * (y + .5f - center.y));
                    float cov = radius - d + .5f;
                    if (cov <= 0f) continue;
                    Color32 col = cov >= 1.5f ? fill : edge;
                    int idx = (GeoH - 1 - y) * GeoW + x;
                    BasePixels[idx] = cov >= 1f ? col : Color32.Lerp(BasePixels[idx], col, Mathf.Clamp01(cov));
                }
            }
        }

        RouteChart chart;
        WildernessCartography geoMap;
        string vantageLabel = "GROUND VIEW  •  24m SCOUT";
        public float CurrentScoutRadius => geoMap?.CurrentRadius ?? GroundScoutRadius;
        public float ExploredFraction => geoMap?.ExploredFraction ?? 0f;
        public bool IsMapRevealed(Vector3 worldPos) => geoMap == null || geoMap.IsRevealed(worldPos);

        void LocatePlayer()
        {
            if (!ReferenceEquals(chart?.Layout, d.Layout) || geoMap == null || geoMap.Seed != d.Layout.Seed)
            {
                chart = new RouteChart(d.Layout, d.ReturnPoint);
                geoMap?.Dispose();
                geoMap = new WildernessCartography(d.Layout, d.Harvest, d.Layout.Rooms[chart.Home].Center);
            }
            Vector3 eye = d.Camera.transform.position;
            chart.Locate(eye);
            float localHeight = (eye.y - 1.62f) - d.Layout.Rooms[chart.Here].Center.y;
            float radius;
            if (localHeight >= 4.5f) { radius = RooftopScoutRadius; vantageLabel = "ROOFTOP VANTAGE  •  64m SCOUT"; }
            else if (localHeight >= 1.8f) { radius = MidScoutRadius; vantageLabel = "HIGH GROUND  •  40m SCOUT"; }
            else { radius = GroundScoutRadius; vantageLabel = "GROUND VIEW  •  24m SCOUT"; }
            geoMap?.Update(eye, radius);
        }

        Vector3 NearestKnownExtraction(out bool isWild, out int[] route)
        {
            isWild = false;
            Vector3 best = d.ReturnPoint;
            var targets = new List<int> { chart.Home };
            var roomToArch = new Dictionary<int, (Vector3 pos, bool wild)> { [chart.Home] = (d.ReturnPoint, false) };
            for (int i = 1; i < d.ExtractionPoints.Count; i++)
            {
                Vector3 wp = d.ExtractionPoints[i];
                if (!IsMapRevealed(wp)) continue;
                int roomIdx = chart.Nearest(wp);
                if (!targets.Contains(roomIdx)) targets.Add(roomIdx);
                roomToArch[roomIdx] = (wp, true);
            }
            route = chart.ShortestPath(chart.Here, targets);
            if (route.Length > 0 && roomToArch.TryGetValue(route[route.Length - 1], out var hit))
            {
                best = hit.pos;
                isWild = hit.wild;
            }
            return best;
        }

        string Place(int i) => d.DistrictNames != null && (uint)i < d.DistrictNames.Length
            ? d.DistrictNames[i] : d.AreaName ?? "Wilds";
        string City(int i) => d.DistrictFactions != null && (uint)i < d.DistrictFactions.Length
            ? d.DistrictFactions[i] ?? "harvest" : "harvest";
        static Color Banner(string faction) => faction switch
        {
            "forge" => Ember, "vanguard" => Hex(0x9ccaff), "arcana" => Hex(0xdcb0ff),
            "divine" => Hex(0xffced0), "merchant" => Gold, _ => Hex(0x9bd79c)
        };
        static string Specialty(string faction) => faction switch
        {
            "forge" => "Materials", "vanguard" => "Gear", "arcana" => "Knowledge",
            "divine" => "Relics", "merchant" => "Gold", _ => "Supplies"
        };
        static string FactionGlyph(string faction) => faction switch
        {
            "forge" => UiArt.Flame, "vanguard" => UiArt.Shield, "merchant" => UiArt.Bag,
            "arcana" => UiArt.Star, "divine" => UiArt.Circle, _ => UiArt.Flask
        };

        string BankDirection()
        {
            var archPos = NearestKnownExtraction(out bool wild, out var path);
            if ((d.Camera.transform.position - archPos).sqrMagnitude <= 144f || path.Length <= 1)
                return wild ? $"{Key(BindAction.Interact)}   /   Extract at wild waystone"
                    : $"{Key(BindAction.Interact)}   /   Bank at the gold arch";
            int cur = path[0], to = path[1];
            Vector3 v = d.Layout.Rooms[to].Center - d.Layout.Rooms[cur].Center;
            string way = Mathf.Abs(v.x) > Mathf.Abs(v.z) ? (v.x > 0 ? "East" : "West") : (v.z > 0 ? "North" : "South");
            return way + " to " + Place(to);
        }

        void DistrictMap()
        {
            Fill(-2000, -2000, 5280, 4720, A(Ink, .65f));
            Card(31, 28, 1218, 664);
            Label(60, 44, 300, 38, "The Reclaimed Wilds", 26, White, Left, true);
            Label(364, 49, 326, 32, $"{ExploredFraction * 100f:0}% charted  •  {vantageLabel}", 14, CurrentScoutRadius >= RooftopScoutRadius ? Gold : Teal, Left, true);
            Label(690, 49, 166, 32, $"North up   /   {Key(BindAction.Map)}", 14, Grey, Right);
            chart.Landmarks(d.Markers);
            Fill(60, 90, GeoW, 1, Border);
            Fill(884, 49, 1, 621, Border);

            var nearestArch = NearestKnownExtraction(out _, out var routePath);
            Vector3 eye = d.Camera.transform.position;
            Vector2 playerPx = geoMap.WorldToPixel(eye);
            BeginGroup(GeoRect);
            try
            {
                Image(geoMap.Upload(), 0, 0, GeoW, GeoH, Color.white);

                // Discovered room faction badges and names.
                for (int i = 0; i < d.Layout.Rooms.Count; i++)
                {
                    var room = d.Layout.Rooms[i];
                    if (i != chart.Home && !IsMapRevealed(room.Center)) continue;
                    Vector2 pos = geoMap.WorldToPixel(room.Center);
                    string city = City(i);
                    Color banner = Banner(city);
                    Fill(pos.x - 10, pos.y - 10, 20, 20, A(Ink, .85f));
                    Icon(FactionGlyph(city), pos.x - 8, pos.y - 8, 16, banner);
                    Label(pos.x - 52, pos.y + 11, 104, 18, i == chart.Home ? "Safe Haven" : Place(i), 11, White, Center, i == chart.Home);
                }

                // Safe Haven return arch (always visible as home anchor).
                Vector2 homePx = geoMap.WorldToPixel(d.ReturnPoint);
                Icon(ArchGlyph, homePx.x - 11, homePx.y - 11, 22, Gold);

                // Discovered wild waystone extraction arches.
                for (int i = 1; i < d.ExtractionPoints.Count; i++)
                {
                    Vector3 wp = d.ExtractionPoints[i];
                    if (!IsMapRevealed(wp)) continue;
                    Vector2 px = geoMap.WorldToPixel(wp);
                    Dot(px.x, px.y, 24, A(Ink, .9f));
                    Icon(ArchGlyph, px.x - 10, px.y - 10, 20, Teal);
                }

                // Discovered Beacons & Keeper only.
                foreach (var m in d.Markers)
                {
                    if (m.Symbol is not (MapSymbol.Waypoint or MapSymbol.Boss)) continue;
                    if (!IsMapRevealed(m.Position)) continue;
                    Vector2 px = geoMap.WorldToPixel(m.Position);
                    if (m.Symbol == MapSymbol.Waypoint)
                        Icon(UiArt.Star, px.x - 9, px.y - 9, 18, Teal);
                    else
                        Icon(UiArt.Skills[14], px.x - 10, px.y - 10, 20, Red);
                }
            }
            finally { EndGroup(); }

            // Draw rotated line segments outside BeginGroup (Line() rejects clipped groups).
            void ClipLine(Vector2 a, Vector2 b, Color col, float weight)
            {
                if (a.x < 1f || a.x > GeoW - 1f || a.y < 1f || a.y > GeoH - 1f ||
                    b.x < 1f || b.x > GeoW - 1f || b.y < 1f || b.y > GeoH - 1f) return;
                Line(GeoRect.x + a.x, GeoRect.y + a.y, GeoRect.x + b.x, GeoRect.y + b.y, col, weight);
            }

            // Route line along discovered rooms to nearest known extraction arch.
            for (int k = 0; k < routePath.Length - 1; k++)
            {
                Vector2 a = geoMap.WorldToPixel(d.Layout.Rooms[routePath[k]].Center);
                Vector2 b = geoMap.WorldToPixel(d.Layout.Rooms[routePath[k + 1]].Center);
                ClipLine(a, b, A(Gold, .72f), 2.5f);
            }

            // Current scouting radius circle around player.
            float sightR = CurrentScoutRadius * geoMap.Scale;
            Color ringCol = CurrentScoutRadius >= RooftopScoutRadius ? A(Gold, .45f) : A(Teal, .35f);
            const int segs = 48;
            for (int s = 0; s < segs; s++)
            {
                float a0 = s * Mathf.PI * 2f / segs;
                float a1 = (s + 1) * Mathf.PI * 2f / segs;
                ClipLine(
                    new Vector2(playerPx.x + Mathf.Cos(a0) * sightR, playerPx.y + Mathf.Sin(a0) * sightR),
                    new Vector2(playerPx.x + Mathf.Cos(a1) * sightR, playerPx.y + Mathf.Sin(a1) * sightR),
                    ringCol, 1.2f);
            }

            // Player directional arrow.
            float yaw = d.Camera.transform.eulerAngles.y * Mathf.Deg2Rad;
            Vector2 fwd = new(Mathf.Sin(yaw), -Mathf.Cos(yaw));
            Vector2 side = new(-fwd.y * 5f, fwd.x * 5f);
            ClipLine(playerPx - fwd * 5f - side, playerPx + fwd * 8f, Ink, 4f);
            ClipLine(playerPx - fwd * 5f + side, playerPx + fwd * 8f, Ink, 4f);
            ClipLine(playerPx - fwd * 5f - side, playerPx + fwd * 8f, Teal, 2f);
            ClipLine(playerPx - fwd * 5f + side, playerPx + fwd * 8f, Teal, 2f);
            Fill(GeoRect.x, GeoRect.y, GeoW, 1, Border);
            Fill(GeoRect.x, GeoRect.yMax - 1, GeoW, 1, Border);
            Fill(GeoRect.x, GeoRect.y, 1, GeoH, Border);
            Fill(GeoRect.xMax - 1, GeoRect.y, 1, GeoH, Border);

            Diamond(70, 652, 5, Teal);
            Label(82, 635, 42, 34, "You", 14, Teal, Left);
            Icon(ArchGlyph, 127, 640, 22, Gold);
            Label(153, 635, 86, 34, "Safe Haven", 14, Gold, Left);
            Icon(ArchGlyph, 241, 640, 22, Teal);
            Label(267, 635, 76, 34, "Wild arch", 14, Teal, Left);
            Icon(UiArt.Star, 346, 641, 20, Teal);
            Label(370, 635, 68, 34, "Beacon", 14, Teal, Left);
            Icon(UiArt.Skills[14], 442, 641, 20, Red);
            Label(466, 635, 68, 34, "Keeper", 14, Red, Left);
            Label(538, 635, 318, 34, $"Seed {d.Layout.Seed}  /  {BuildId}", 14, Grey, Right);

            int at = chart.Here;
            bool relaxed = d.Options.RelaxedVaultTimer;
            Color timer = !relaxed && d.Away && d.DistrictSeconds <= 120 ? Red : Gold;
            Label(911, 51, 304, 29, d.Away ? (relaxed ? "RELAXED  TIMER" : "RETURN  BEFORE  ZERO") : "SAFE  HAVEN", 14, timer, Left, true);
            Label(909, 78, 303, 54, relaxed ? "RELAXED" : d.Away ? Clock(d.DistrictSeconds) : "20:00", 39, White, Left, true);
            Label(912, 132, 306, 50, d.Away ? BankDirection() : "Cross north into the wild outskirts.", 17, Teal, TextAnchor.UpperLeft, false, true);
            Section(911, 194, 304, $"CONTRACT     /     {Key(BindAction.Journal)}   JOURNAL");
            Label(911, 233, 302, 30, d.Contract, 20, White, Left, true);
            Label(911, 274, 305, 57, d.Objective, 16, Grey, TextAnchor.UpperLeft, false, true);
            Section(911, 335, 304, "FACTION  SIGNATURES  (LOOT)");
            int row = 0;
            foreach (string id in DistrictKey)
            {
                int y = 378 + row++ * 32;
                if (id == City(at)) Fill(904, y, 317, 30, Tint(Banner(id), .18f));
                Icon(FactionGlyph(id), 912, y + 6, 18, Banner(id));
                Label(937, y, 129, 30, id.ToUpperInvariant(), 14, Banner(id), Left, true);
                Label(1066, y, 145, 30, Specialty(id), 16, White, Right);
            }
            Label(911, 594, 307, 74, $"Climb 3F rooftops to scout distant faction crests & lift the fog. {Key(BindAction.Interact)} at any known arch banks your haul.", 15, Grey, TextAnchor.UpperLeft, false, true);
            _ = nearestArch;
        }
        static readonly string[] DistrictKey = { "harvest", "forge", "vanguard", "merchant", "arcana", "divine" };

        public string CurrentTelemetry()
        {
            if (d?.Layout == null) return "";
            if (d.Camera && d.Layout.Rooms.Count > 0) LocatePlayer();
            int i = chart?.Here >= 0 ? chart.Here : 0;
            string district = chart?.Layout == d.Layout && chart != null ? City(i).ToUpperInvariant() + " / " + Place(i) : (d.AreaName ?? "Wilds");
            float feetY = d.Camera ? d.Camera.transform.position.y - 1.62f : 0f;
            string timerText = d.Options.RelaxedVaultTimer ? Clock(d.DistrictSeconds) + " (Relaxed)" : Clock(d.DistrictSeconds);
            return BuildStamp.FormatTelemetry(Application.platform, d.Layout.Seed, district, feetY, d.Contract, timerText, d.RunFinds, d.RunKills);
        }

        void CopyTelemetry()
        {
            if (d?.Layout == null) return;
            GUIUtility.systemCopyBuffer = CurrentTelemetry();
            Notify("Copied playtest telemetry");
        }

        void DistrictHud()
        {
            int i = chart.Here;
            bool relaxed = d.Options.RelaxedVaultTimer;
            bool hurry = !relaxed && d.Away && d.DistrictSeconds <= 120;
            Color timer = hurry ? Red : d.Away ? Gold : Teal;
            float feetY = d.Camera ? d.Camera.transform.position.y - 1.62f : 0f;
            string timerText = relaxed ? "RELAXED" : Clock(d.DistrictSeconds);
            Fill(332, 4, 660, 22, A(Ink, .84f));
            Fill(332, 25, 660, 1, A(Gold, .42f));
            Label(338, 4, 648, 22, BuildStamp.FormatHudOverlay(d.Layout.Seed, Place(i), feetY, d.Contract, timerText, d.RunFinds, d.RunKills), 12, Grey, Center, false);
            Fill(21, 22, 302, 133, A(Ink, .89f));
            Fill(21, 22, 3, 133, timer);
            Label(37, 27, 192, 22, i == chart.Home ? "SAFE HAVEN" : City(i).ToUpperInvariant(), 13, i == chart.Home ? Gold : Banner(City(i)), Left, true);
            Label(37, 50, 195, 27, Place(i), 19, White, Left, true);
            Label(232, 32, 78, 34, d.Away ? (relaxed ? "RELAXED" : Clock(d.DistrictSeconds)) : "SAFE", 22, timer, Right, true);
            Fill(37, 83, 271, 1, Tint(Grey, .45f));
            if (d.Away) Fill(37, 82, 271 * (relaxed ? 1f : Mathf.Clamp01(d.DistrictSeconds / 1200)), 3, timer);
            Label(37, 90, 272, 24, $"{Key(BindAction.Journal)}    /    " + (d.Away ? d.Contract : "Contract   •   " + d.Contract), 15, Gold, Left, true);
            Label(37, 114, 272, 40, d.Away ? d.Objective : relaxed ? "Cross north into the wilds. Relaxed timer enabled." : "Cross north into the wilds. Return within 20 minutes.", 15, White, TextAnchor.UpperLeft, false, true);
            if (!string.IsNullOrEmpty(d.Status) && !d.Status.StartsWith("G   "))
            {
                Fill(21, 160, 302, 29, A(Ink, .79f));
                Label(37, 160, 272, 29, d.Status, 15, Teal, Left, true);
            }
            if (d.Away)
            {
                Fill(1006, 233, 252, 62, A(Ink, .88f));
                Icon(ArchGlyph, 1017, 246, 33, Gold);
                Label(1060, 238, 189, 24, hurry ? "RETURN NOW" : "EXTRACTION", 14, timer, Left, true);
                Label(1060, 260, 189, 29, BankDirection(), 15, White, Left);
            }
            else
            {
                Fill(1057, 233, 201, 59, A(Ink, .90f));
                bool first = d.Hero.DistrictRoll == 0;
                Label(1067, 236, 181, 24, first ? "FIRST STEPS" : "SAFE HAVEN", 14, Gold, Left, true);
                Label(1067, 259, 181, 27, first ? $"WASD  Move     {Key(BindAction.Interact)}  Gather" : $"{Key(BindAction.Interact)}   Use arch or storage", 15, White, Left);
            }
        }
    }
}
