using System;
using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Vector3;

namespace Ashenfall.World
{
    public sealed partial class WorldRuntime
    {
        enum Surface { Plain, Paving, Wood, Roof, Wall, Water, Crystal, Grass, Ink, Sky }
        readonly Dictionary<(Color, Surface), Material> harvestMaterials = new();
        public int HarvestObjectivesCompleted { get; private set; }

        public static WorldRuntime BuildHarvest(HarvestDesign design, DungeonLayoutData layout,
            IGameEventBus bus, WorldHooks hooks, Func<bool, ItemData> createLoot)
        {
            var world = new GameObject(design.Name).AddComponent<WorldRuntime>();
            world.Layout = layout;
            world.bus = bus;
            world.hooks = hooks;
            world.rng = new DeterministicRng(layout.Seed);
            world.Palette = new WorldPalette(ActId.Sanctuary);
            world.restoreLighting = CaptureLighting();
            try
            {
                world.BuildHarvestGeometry(design, createLoot);
                Physics.SyncTransforms();
                return world;
            }
            catch
            {
                world.Clear();
                throw;
            }
        }

        void BuildHarvestGeometry(HarvestDesign design, Func<bool, ItemData> createLoot)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.54f, .57f, .59f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = .008f;
            RenderSettings.fogColor = HarvestSky;
            var sun = new GameObject("Harvest sunlight").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = .64f;
            sun.shadowBias = .025f;
            sun.shadowNormalBias = .23f;
            PaintSky();
            sun.color = new Color(1, .93f, .78f);
            Color sandstone = design.Tint("stone");
            foreach (var link in design.Links)
            {
                Vector3 lateral = link.PassageAlongZ ? right : forward;
                var path = new Stonework(Palette, transform, "Aqueduct crossing", zero);
                path.SkewBox(link.Start, link.End, lateral * (link.PassageWidth/2), .7f);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 offset = lateral * (side * (link.PassageWidth/2 - .1f)) + up * .9f;
                    path.SkewBox(link.Start + offset, link.End + offset, lateral * .099f, .9f);
                }
                path.Root.gameObject.AddComponent<MeshCollider>().sharedMesh = FinishHarvest(path, sandstone, Surface.Paving);
            }

            for (int i = 0; i < design.Centers.Length; i++)
            {
                var room = design.Data.rooms[i];
                var root = new GameObject(room.name).transform;
                root.SetParent(transform, false);
                root.localPosition = design.Centers[i];
                var floor = new Stonework(Palette, root, "Ground", zero);
                Block(floor, down * .35f, new Vector3(room.width, .7f, room.depth));
                FinishHarvest(floor, design.Tint(room.ground), room.ground is "meadow" or "grass" or "earth" ? Surface.Grass : Surface.Paving);
                BuildHarvestBoundary(root, room, sandstone);
                foreach (var prop in room.objects)
                    if (!prop.inactive) BuildHarvestProp(root, prop, design.Tint(prop.material), createLoot, design.ObjectiveCount, room);
                StreetFurniture(root, design, room);
                BatchStreet(root);
            }
        }

        static Color HarvestSky => new(.64f, .81f, .88f);

        void BuildHarvestBoundary(Transform root, HarvestDesign.Room room, Color tint)
        {
            var boundary = new Stonework(Palette, root, "Terrace perimeter", zero);
            foreach (string side in new[] { "N", "E", "S", "W" })
            {
                var edge = new HarvestDesign.Exit { side = side };
                float half = (edge.Horizontal ? room.width : room.depth)/2;
                float cursor = -half;
                var openings = new List<HarvestDesign.Exit>();
                foreach (var exit in room.exits)
                    if (exit.side == side) openings.Add(exit);
                openings.Sort((a, b) => a.offset.CompareTo(b.offset));
                foreach (var exit in openings)
                {
                    Segment(cursor, exit.offset - exit.width/2);
                    cursor = exit.offset + exit.width/2;
                }
                Segment(cursor, half);

                void Segment(float from, float to)
                {
                    if (to - from < .001f) return;
                    float endTrim = edge.Horizontal ? 0 : .28f;
                    from = Mathf.Max(from, -half + endTrim);
                    to = Mathf.Min(to, half - endTrim);
                    if (to <= from) return;
                    float center = (from + to)/2;
                    var along = edge.Horizontal ? right : forward;
                    Vector3 position = edge.Mouth(room) - edge.Direction * .14f + along * center;
                    var size = edge.Horizontal ? new Vector3(to - from, 2.6f, .28f) : new Vector3(.28f, 2.6f, to - from);
                    Block(boundary, position + up * 1.3f, size);
                }
            }
            FinishHarvest(boundary, tint, Surface.Wall);
        }

        void BuildHarvestProp(Transform root, HarvestDesign.Prop prop, Color tint, Func<bool, ItemData> createLoot, int goal, HarvestDesign.Room room)
        {
            var shape = new Stonework(Palette, root, prop.id, prop.Position, prop.yaw % 360);
            var size = prop.Size;
            switch (prop.kind)
            {
                case "arch":
                    Block(shape, new Vector3(-size.x * .425f, size.y * .35f, 0), Vector3.Scale(size, new Vector3(.15f, .7f, 1)));
                    Block(shape, new Vector3(size.x * .425f, size.y * .35f, 0), Vector3.Scale(size, new Vector3(.15f, .7f, 1)));
                    Block(shape, up * (size.y * .85f), Vector3.Scale(size, new Vector3(1, .3f, 1)));
                    break;
                case "column":
                    Ellipse(shape, zero, size, 1, 16);
                    break;
                case "rock":
                    Ellipse(shape, zero, size, .5f, 8);
                    break;
                case "tree":
                    var trunk = new Stonework(Palette, shape.Root, "Trunk", zero);
                    Ellipse(trunk, zero, Vector3.Scale(size, new Vector3(.2f, .48f, .2f)), .8f, 8);
                    var canopy = new Stonework(Palette, shape.Root, "Canopy", up * (size.y * .45f));
                    Ellipse(canopy, zero, Vector3.Scale(size, new Vector3(1, .55f, 1)), .35f, 8, false);
                    for (int n=0; n<4; n++)
                    {
                        var branch = Quaternion.Euler(0,90*n+36,0)*right;
                        var crown = Scale(size,branch*.24f + up*(.06f+n*.038f));
                        canopy.Pillar(crown,size.x*.20f,size.x*.12f,size.y*.31f,Finish.White,6);
                    }
                    FinishHarvest(canopy, tint);
                    FinishHarvest(trunk, new Color(.38f, .23f, .12f), Surface.Wood);
                    return;
                case "stall":
                    BuildHarvestStall(shape, size, tint);
                    return;
                case "box" when prop.id.StartsWith("roof_", StringComparison.Ordinal):
                    shape.Hip(size);
                    var mesh = FinishHarvest(shape, tint, Surface.Roof);
                    shape.Root.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
                    return;
                case "spawn":
                    var glyph = new Stonework(Palette, shape.Root, "Arrival glyph", up * .025f);
                    glyph.Root.localScale = new Vector3(size.x, 1, size.z);
                    glyph.Ring(zero, .45f, .1f, Mathf.Min(size.y, .04f), Finish.White, flat: true);
                    FinishHarvest(glyph, tint);
                    return;
                case "enemy":
                    // Authoring marker only. The spawn is placed by CreateLayout, never drawn on the street.
                    return;
                case "loot" when prop.reward != null:
                    BindReward(shape, prop, room, size);
                    break;
                case "loot":
                    Block(shape, up * (size.y * .5f), size, false);
                    Add(shape, WorldObjectKind.Chest, "G • Open provision cache", _ =>
                    {
                        Drop(createLoot(false), shape.Root.position);
                        shape.Root.gameObject.SetActive(false);
                    }, Mathf.Clamp(size.y, .4f, 1.6f));
                    break;
                case "objective":
                    Ellipse(shape, zero, size, .45f, 4, false);
                    WorldObject objective = null;
                    objective = Add(shape, WorldObjectKind.Waypoint, "G • Attune alchemy beacon", _ =>
                    {
                        HarvestObjectivesCompleted++;
                        bus?.Publish(new HarvestAudioEvent { CueId = HarvestAudioEvent.CueBeaconAttune, Position = shape.Root.position, Spatial = true });
                        if (HarvestObjectivesCompleted == goal)
                        {
                            Drop(createLoot(true), shape.Root.position);
                            hooks.Notify?.Invoke("Harvest complete • Alchemy reward uncovered");
                        }
                        else hooks.Notify?.Invoke($"Beacon attuned • {HarvestObjectivesCompleted}/{goal}");
                        objective.Use = null;
                    }, Mathf.Clamp(size.y, .4f, 1.6f));
                    objective.VaultKind = VaultInteractionKind.Monolith;
                    break;
                default:
                    Block(shape, up * (size.y * .5f), size, prop.kind != "water");
                    break;
            }
            Surface surface = prop.kind switch
            {
                "water" => Surface.Water,
                "arch" or "wall" => Surface.Wall,
                "objective" => Surface.Crystal,
                "box" when prop.material == "timber" => Surface.Wood,
                "box" when prop.h > 1.3f && prop.w > .8f => Surface.Wall,
                _ when prop.material == "glow" => Surface.Crystal,
                _ => Surface.Plain
            };
            FinishHarvest(shape, tint, surface);
            if (prop.reward != null || prop.kind=="objective") PrizeTrim(shape,prop);
        }

        void BuildHarvestStall(Stonework shape, Vector3 size, Color tint)
        {
            var frame = new Stonework(Palette, shape.Root, "Stall frame", zero);
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                    Block(frame, new Vector3(x * size.x * .45f, size.y * .4f, z * size.z * .45f),
                        Vector3.Scale(size, new Vector3(.06f, .8f, .06f)));
            Block(frame, new Vector3(0, size.y * .38f, size.z * .34f),
                Vector3.Scale(size, new Vector3(.92f, .08f, .25f)));
            FinishHarvest(frame, new Color(.43f, .29f, .14f));
            var canopy = new Stonework(Palette, shape.Root, "Canopy", up * (size.y * .75f));
            canopy.Hip(new Vector3(size.x, size.y * .25f, size.z));
            var mesh = FinishHarvest(canopy, tint);
            canopy.Root.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        void Ellipse(Stonework shape, Vector3 position, Vector3 size, float taper, int sides, bool solid = true)
        {
            var mesh = new Stonework(Palette, shape.Root, "Faceted proxy", position);
            mesh.Root.localScale = size;
            // Put the polygon vertices on both authored footprint axes.
            mesh.Root.localRotation = Quaternion.Euler(0, 180f/sides, 0);
            mesh.Pillar(zero, .5f, .5f * taper, 1, Finish.White, sides);
            var geometry = mesh.FinishMesh();
            if (solid) mesh.Root.gameObject.AddComponent<MeshCollider>().sharedMesh = geometry;
        }

        static void Block(Stonework shape, Vector3 center, Vector3 size, bool solid = true)
        {
            shape.Box(center, size, Finish.White);
            if (solid) shape.Solid(center, size);
        }

        Mesh FinishHarvest(Stonework shape, Color tint, Surface surface = Surface.Plain)
        {
            var mesh = shape.FinishMesh();
            if (!harvestMaterials.TryGetValue((tint, surface), out var material))
            {
                var shader = Resources.Load<Shader>("Shaders/Harvest");
                if (!shader || !shader.isSupported)
                    shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
                material = new Material(shader) { color = tint };
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface",(int)surface);
                harvestMaterials.Add((tint, surface), material);
            }
            foreach (var renderer in shape.Root.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = material;
            return mesh;
        }
    }
}
