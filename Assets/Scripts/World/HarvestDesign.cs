using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.World
{
    public sealed partial class HarvestDesign
    {
        public const string Resource = "WorldDesign/harvest";
        const float Gap = 6.6f;
        static readonly Regex Identifier = new(@"\A[a-z0-9_]{1,64}\z");
        static readonly string[] Kinds =
            { "box", "column", "tree", "wall", "water", "spawn", "enemy", "loot", "objective", "arch", "stall", "rock" };

        [DataContract] internal sealed class FileData
        {
            [DataMember(IsRequired = true)] public int version;
            [DataMember(IsRequired = true)] public string id, name, start;
            [DataMember(IsRequired = true)] public Swatch[] palette;
            [DataMember(IsRequired = true)] public Room[] rooms;
            [DataMember] public int seed;
            [DataMember] public Building[] buildings;
        }

        [DataContract] internal sealed class Swatch
        {
            [DataMember(IsRequired = true)] public string id, color;
        }

        [DataContract] internal sealed class Pit
        {
            [DataMember] public float x, z, w, d, depth;
            [DataMember] public string material;
        }

        [DataContract] internal sealed class Room
        {
            [DataMember(IsRequired = true)] public string id, name, kind, ground;
            [DataMember] public string faction;
            [DataMember] public int? budget;
            [DataMember] public float elevation;
            [DataMember] public Pit pit;
            [DataMember(IsRequired = true)] public float width, depth;
            [DataMember(IsRequired = true)] public Exit[] exits;
            [DataMember(IsRequired = true)] public Prop[] objects;
            [DataMember] public Lot[] lots;
            [DataMember] public Encounter[] encounters;
            public Room Copy() => (Room)MemberwiseClone();
        }

        // Only authored patrol routes are needed at runtime. Waves, budgets and simulation stay in Studio.
        [DataContract] internal sealed class Encounter
        {
            [DataMember] public string id, kind;
            [DataMember] public Slot[] slots;
            [DataMember] public Point[] route;
        }

        [DataContract] internal sealed class Slot
        {
            [DataMember] public string marker, role;
        }

        [DataContract] internal sealed class Point
        {
            [DataMember] public float x, z;
        }

        [DataContract] internal sealed class Exit
        {
            [DataMember(IsRequired = true)] public string side, to;
            [DataMember(IsRequired = true)] public float offset, width;

            public Vector3 Direction => side switch
            {
                "N" => Vector3.forward, "S" => Vector3.back, "E" => Vector3.right, _ => Vector3.left
            };

            public Vector3 Mouth(Room room) => Direction *
                (Horizontal ? room.depth / 2 : room.width / 2) +
                (Horizontal ? Vector3.right : Vector3.forward) * offset;

            public bool Horizontal => side is "N" or "S";
        }

        [DataContract] internal sealed class Reward
        {
            [DataMember(IsRequired = true)] public string family, role, action, label;
            [DataMember(IsRequired = true)] public int chance;
            public int Cost => role switch { "ambient" => 1, "specialty" => 2, "discovery" => 3, "guarded" => 4, _ => 0 };
        }

        [DataContract] internal sealed class Prop
        {
            [DataMember(IsRequired = true)] public string id, kind, material;
            [DataMember(IsRequired = true)] public float x, y, z, w, h, d, yaw;

            [DataMember] public Reward reward;
            public Prop Copy() => (Prop)MemberwiseClone();
            [DataMember] public bool inactive;
            public Vector3 Position => new(x, y, z);
            public Vector3 Size => new(w, h, d);
        }

        readonly Dictionary<string, Color> colors = new()
        {
            ["grass"] = new Color32(115, 153, 75, 255), ["stone"] = new Color32(219, 196, 153, 255),
            ["wood"] = new Color32(136, 87, 51, 255), ["water"] = new Color32(60, 193, 190, 255),
            ["soil"] = new Color32(137, 103, 65, 255), ["gold"] = new Color32(247, 190, 74, 255)
        };
        internal Color Tint(string id) => colors[id];
        internal readonly FileData Data;
        internal readonly Vector3[] Centers;
        internal readonly int[] StepsHome;
        internal readonly List<RoomConnection> Links = new();
        public readonly int Start;
        public string[] RoomNames { get; }
        public string[] RoomFactions { get; }
        public int Seed => Math.Max(1, Data.seed);
        public int ActiveSources { get; }
        public string Name => Data.name;
        public int ObjectiveCount { get; }
        // Rooms holding one of this seed's active alchemy beacons, in room order, and the Keeper's arena.
        public string[] BeaconRoomNames { get; }
        public string KeeperRoomName { get; }

        public static bool TryParse(string json, out HarvestDesign design, out string error)
        {
            design = null;
            try
            {
                Require(!string.IsNullOrWhiteSpace(json) && json.Length <= 8_000_000, "Expected a JSON object up to 8 MB.");
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
                var serializer = new DataContractJsonSerializer(typeof(FileData));
                design = new HarvestDesign((FileData)serializer.ReadObject(stream));
                error = null;
                return true;
            }
            catch (Exception e) when (e is SerializationException or System.Xml.XmlException or InvalidDataException or FormatException or OverflowException)
            {
                error = e.InnerException?.Message ?? e.Message;
                return false;
            }
        }

        HarvestDesign(FileData data)
        {
            Data = data;
            Require(data != null && data.version == 1 && data.id == "harvest" && NameValid(data.name), "Expected Harvest version 1 and a display name.");
            Require(data.palette != null && data.palette.Length <= 64 && data.rooms != null &&
                data.rooms.Length is >= 1 and <= 64, "Expected 1–64 rooms and at most 64 palette entries.");
            var swatches = new HashSet<string>();
            foreach (var swatch in data.palette)
            {
                Require(swatch != null && Id(swatch.id) && swatches.Add(swatch.id) && swatch.color != null &&
                    Regex.IsMatch(swatch.color, @"\A#[0-9a-fA-F]{6}\z"), "Invalid or duplicate palette entry.");
                ColorUtility.TryParseHtmlString(swatch.color, out var color);
                colors[swatch.id] = color;
            }
            var rooms = new Dictionary<string, int>();
            for (int i = 0; i < data.rooms.Length; i++)
            {
                var room = data.rooms[i];
                Require(room != null && Id(room.id) && rooms.TryAdd(room.id, i), "Invalid or duplicate room ID.");
                ValidateRoom(room);
                ObjectiveCount += room.objects.Count(p => p.kind == "objective" && !p.inactive);
                ActiveSources += room.objects.Count(p => p.kind == "loot" && !p.inactive);
            }
            Require(Id(data.start) && rooms.ContainsKey(data.start), "Start must reference an existing room.");
            Start = rooms[data.start];
            RoomNames = data.rooms.Select(r => r.name).ToArray();
            RoomFactions = data.rooms.Select(r => r.faction ?? "harvest").ToArray();
            BeaconRoomNames = data.rooms.Where(r => r.objects.Any(p => p.kind == "objective" && !p.inactive))
                .Select(r => r.name).ToArray();
            KeeperRoomName = data.rooms.FirstOrDefault(r => r.objects.Any(p => p.kind == "enemy" && p.id == "keeper" && !p.inactive))?.name;
            ValidateLibrary();
            Centers = new Vector3[data.rooms.Length];
            StepsHome = new int[data.rooms.Length];
            Place(rooms);
        }

        void ValidateRoom(Room room)
        {
            Require(NameValid(room.name) && Id(room.kind) && Id(room.ground) && colors.ContainsKey(room.ground) &&
                Range(room.width, 4, 256) && Range(room.depth, 4, 256), $"Invalid room attributes in {room.id}.");
            Require(room.exits != null && room.exits.Length <= 16 && room.objects != null &&
                room.objects.Length <= 1024, $"Expected at most 16 exits and 1024 objects in {room.id}.");
            Require(Range(room.elevation, -32f, 64f), $"Invalid elevation in {room.id}.");
            if (room.pit != null)
            {
                var p = room.pit;
                Require(Id(p.material) && colors.ContainsKey(p.material) && Range(p.depth, .5f, 8f) &&
                    Range(p.w, 2f, room.width - 4f) && Range(p.d, 2f, room.depth - 4f) &&
                    float.IsFinite(p.x) && float.IsFinite(p.z) &&
                    Mathf.Abs(p.x) + p.w * .5f <= room.width * .5f - 1.5f &&
                    Mathf.Abs(p.z) + p.d * .5f <= room.depth * .5f - 1.5f,
                    $"Invalid pit in {room.id}.");
            }
            var ids = new HashSet<string>();
            Require(room.faction is null or "harvest" or "forge" or "arcana" or "merchant" or "vanguard" or "divine", $"Invalid faction in {room.id}.");
            int remaining = room.budget ?? 512;
            Require(remaining is >= 0 and <= 512, $"Invalid loot budget in {room.id}.");
            int spawns = 0;
            foreach (var prop in room.objects)
            {
                Require(prop != null && Id(prop.id) && ids.Add(prop.id) && Kinds.Contains(prop.kind) &&
                    Id(prop.material) && colors.ContainsKey(prop.material) &&
                    Range(prop.x, -room.width/2, room.width/2) && Range(prop.z, -room.depth/2, room.depth/2) &&
                    Range(prop.y, -256, 256) && float.IsFinite(prop.yaw) &&
                    Range(prop.w, .01f, 256) && Range(prop.h, .01f, 256) && Range(prop.d, .01f, 256),
                    $"Invalid object {prop?.id} in {room.id}.");
                Require(!prop.inactive || prop.reward != null || prop.kind is "objective" or "enemy",
                    $"Only reward sources, beacons and enemy markers can be inactive in {room.id}.");
                if (prop.reward is Reward reward)
                {
                    Require(prop.kind == "loot" && reward.Cost > 0 && reward.chance is >= 0 and <= 100 &&
                        NameValid(reward.label) && reward.label.Length <= 32 &&
                        reward.family is "gear" or "gold" or "materials" or "supplies" or "knowledge" or "relic" &&
                        reward.action is "open" or "smash" or "gather", $"Invalid reward in {room.id}/{prop.id}.");
                    if (reward.role == "guarded")
                        Require(reward.action == "open" && room.objects.Any(o => o?.kind == "enemy"), $"Missing guard in {room.id}.");
                    if (!prop.inactive) remaining -= reward.Cost;
                    Require(remaining >= 0, $"Loot budget exceeded in {room.id}.");
                }
                if (prop.kind != "spawn") continue;
                Require(prop.y == 0 && Mathf.Abs(prop.x) <= room.width/2 - .5f &&
                    Mathf.Abs(prop.z) <= room.depth/2 - .5f, $"Spawn in {room.id} needs floor clearance.");
                spawns++;
            }
            Require(spawns == 1, $"Expected one spawn in {room.id}.");
            for (int i = 0; i < room.exits.Length; i++)
            {
                var exit = room.exits[i];
                Require(exit != null && (exit.side is "N" or "S" or "E" or "W") && Id(exit.to) && exit.to != room.id &&
                    Range(exit.width, 2, 256) && float.IsFinite(exit.offset) &&
                    Mathf.Abs(exit.offset) + exit.width/2 + .5f <= (exit.Horizontal ? room.width : room.depth)/2,
                    $"Invalid exit in {room.id}.");
                foreach (var previous in room.exits.Take(i))
                    Require(previous.side != exit.side || (previous.to != exit.to &&
                        Mathf.Abs(previous.offset - exit.offset) >= (previous.width + exit.width)/2 + .5f),
                        $"Duplicate or overlapping exits in {room.id}.");
            }
        }

        void Place(Dictionary<string, int> indices)
        {
            var cells = new Dictionary<int, Vector2Int> { [Start] = Vector2Int.zero };
            var occupied = new HashSet<Vector2Int> { Vector2Int.zero };
            var queue = new Queue<int>();
            var pairs = new List<(int from, Exit exit, int to, Exit back)>();
            queue.Enqueue(Start);
            while (queue.Count > 0)
            {
                int from = queue.Dequeue();
                var room = Data.rooms[from];
                foreach (var exit in room.exits)
                {
                    Require(indices.TryGetValue(exit.to, out int to), $"Unknown destination {exit.to} in {room.id}.");
                    var other = Data.rooms[to];
                    var back = other.exits.FirstOrDefault(e => e.to == room.id && e.Direction == -exit.Direction);
                    Require(back != null && Mathf.Abs(back.width - exit.width) < .001f,
                        $"Exit {room.id} {exit.side} to {exit.to} needs an opposite exit of equal width.");
                    var cell = cells[from] + new Vector2Int((int)exit.Direction.x, (int)exit.Direction.z);
                    if (cells.TryGetValue(to, out var placed))
                        Require(cell == placed, $"Inconsistent compass cycle at {exit.to}.");
                    else
                    {
                        Require(occupied.Add(cell), $"Two rooms occupy compass cell {cell}.");
                        cells.Add(to, cell);
                        StepsHome[to] = StepsHome[from] + 1;
                        queue.Enqueue(to);
                    }
                    if (from < to) pairs.Add((from, exit, to, back));
                }
            }
            Require(cells.Count == Centers.Length, "All rooms must be reachable from start.");

            var columns = CentersForAxis(cells.GroupBy(p => p.Value.x)
                .ToDictionary(g => g.Key, g => g.Max(p => Data.rooms[p.Key].width)));
            var rows = CentersForAxis(cells.GroupBy(p => p.Value.y)
                .ToDictionary(g => g.Key, g => g.Max(p => Data.rooms[p.Key].depth)));
            foreach (var (index, cell) in cells)
                Centers[index] = new Vector3(columns[cell.x], Data.rooms[index].elevation, rows[cell.y]);

            foreach (var (from, exit, to, back) in pairs)
            {
                var start = Centers[from] + exit.Mouth(Data.rooms[from]);
                var end = Centers[to] + back.Mouth(Data.rooms[to]);
                Links.Add(new RoomConnection { From = from, To = to, Start = start, End = end,
                    PassageWidth = exit.width, PassageAlongZ = exit.Horizontal });
            }

        }

        static Dictionary<int, float> CentersForAxis(Dictionary<int, float> sizes)
        {
            var centers = new Dictionary<int, float> { [0] = 0 };
            foreach (int direction in new[] { -1, 1 })
                for (int cell = direction; sizes.TryGetValue(cell, out float size); cell += direction)
                    centers[cell] = centers[cell-direction] + direction * (Gap + (sizes[cell-direction] + size)/2);
            return centers;
        }

        static bool Id(string s) => s != null && Identifier.IsMatch(s);
        static bool NameValid(string s) => !string.IsNullOrWhiteSpace(s) && s.Length <= 80 && !s.Any(char.IsControl);
        static bool Range(float n, float min, float max) => n >= min && n <= max;
        static void Require(bool valid, string message)
        {
            if (!valid) throw new InvalidDataException(message);
        }

        public string District(Vector3 position)
        {
            for (int i = 0; i < Centers.Length; i++)
            {
                var room = Data.rooms[i];
                var offset = position - Centers[i];
                if (Mathf.Abs(offset.x) <= room.width/2 && Mathf.Abs(offset.z) <= room.depth/2)
                    return room.faction is null or "harvest" ? Name :
                        char.ToUpperInvariant(room.faction[0]) + room.faction.Substring(1) + " • " + room.name;
            }
            return Name;
        }

        // Role, threshold and patrol loop travel with each Harvest enemy. The AI reads them to hold
        // treasury gates, perches and avenue rounds, so no Core layout contract changes.
        public DungeonLayoutData CreateLayout(int seed)
        {
            var layout = new DungeonLayoutData { Seed = seed, Act = ActId.Sanctuary, IsHarvest = true };
            for (int i = 0; i < Centers.Length; i++)
            {
                var room = Data.rooms[i];
                layout.Rooms.Add(new RoomData { Center = Centers[i], Size = new Vector3(room.width, 18f, room.depth),
                    Type = i == Start ? RoomType.Entrance : RoomType.Hall });
                foreach (var prop in room.objects)
                {
                    Vector3 position = Centers[i] + prop.Position;
                    if (i == Start && prop.kind == "spawn") layout.PlayerSpawn = position;
                    if (prop.kind != "enemy" || prop.inactive) continue;
                    string role = RoleOf(prop);
                    var spawn = new HarvestSpawnData { Position = position, Role = role, Marker = prop.id, Room = i,
                        Archetype = Choose(room, role, StepsHome[i], prop.id.StartsWith("guard_cmd", StringComparison.Ordinal)) };
                    if (role == "keeper")
                    {
                        spawn.Rank = MonsterRank.Boss;
                        spawn.Boss = BossId.Malakor;
                        spawn.Archetype = MonsterArchetype.Golem;
                    }
                    else if (spawn.Marker.StartsWith("guard_cmd", StringComparison.Ordinal) && StepsHome[i] >= 3)
                        spawn.Rank = MonsterRank.Champion;
                    if (role == "patrol") spawn.Route = Route(room, prop.id, Centers[i]);
                    layout.Spawns.Add(spawn);
                }
            }
            foreach (var link in Links) layout.Connections.Add(link);
            return layout;
        }

        static Vector3[] Route(Room room, string marker, Vector3 center)
        {
            var plan = room.encounters?.FirstOrDefault(e => e.kind == "patrol" && e.route?.Length >= 2 &&
                e.slots != null && e.slots.Any(s => s.marker == marker));
            return plan?.route.Select(p => center + new Vector3(p.x, 0, p.z)).ToArray();
        }

        // Pack composition is where Harvest danger is tuned: scouts one step from Market, mixed
        // defenders at treasuries, commanders and heavier faction archetypes in the deep streets.
        static MonsterArchetype Choose(Room room, string role, int steps, bool commander)
        {
            bool scout = steps <= 1;
            var faction = room.faction ?? "harvest";
            return role switch
            {
                "ranged" => faction switch
                {
                    "arcana" or "divine" => scout ? MonsterArchetype.Archer : MonsterArchetype.BeamCultist,
                    _ => MonsterArchetype.Archer
                },
                "patrol" => faction switch
                {
                    _ when scout => MonsterArchetype.Hound,
                    "forge" => MonsterArchetype.Bomber,
                    "arcana" => MonsterArchetype.Wisp,
                    "divine" => MonsterArchetype.Revenant,
                    "harvest" => room.kind is "bridge" or "courtyard" or "ruin" ? MonsterArchetype.Wisp : MonsterArchetype.Hound,
                    _ => MonsterArchetype.Hound
                },
                _ => scout ? (commander ? MonsterArchetype.ShieldKnight : MonsterArchetype.Swarmer) : faction switch
                {
                    "forge" => commander ? MonsterArchetype.Golem : MonsterArchetype.Brute,
                    "vanguard" => MonsterArchetype.ShieldKnight,
                    "merchant" => MonsterArchetype.Brute,
                    "arcana" => commander ? MonsterArchetype.BeamCultist : MonsterArchetype.Wisp,
                    "divine" => commander ? MonsterArchetype.Gargoyle : MonsterArchetype.Revenant,
                    _ => room.kind is "arena" or "outpost" or "gateway" ? MonsterArchetype.ShieldKnight : MonsterArchetype.Hound
                }
            };
        }
    }

    // Harvest-only extension of the Core spawn record.
    [Serializable]
    public sealed class HarvestSpawnData : MonsterSpawnData
    {
        public string Role;      // guard, ranged, patrol or keeper
        public string Marker;    // Studio enemy marker ID
        public int Room;         // Harvest room index
        public Vector3[] Route;  // world-space patrol loop, patrols only
    }
}
