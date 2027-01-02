using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace Ashenfall.World
{
    public sealed partial class HarvestDesign
    {
        [DataContract] internal sealed class Lot
        {
            [DataMember] public string id;
            [DataMember] public float x, z;
            [DataMember] public int yaw;
            [DataMember] public string[] pool;
        }

        [DataContract] internal sealed class Building
        {
            [DataMember] public string id, name;
            [DataMember] public Prop[] shell, parts;
        }

        readonly Dictionary<string, Building> library = new();

        // Same unsigned hash as Studio rewards.js. C# string.GetHashCode is not portable.
        static uint Roll(int seed, string key)
        {
            unchecked
            {
                uint n = (uint)seed;
                foreach (char ch in key) n = (n ^ ch) * 16777619u;
                n = (n ^ (n >> 16)) * 0x45d9f3bu;
                return n ^ (n >> 16);
            }
        }

        void ValidateLibrary()
        {
            // Older exports contain only final geometry or uncompiled templates.
            if (Data.buildings == null || !Data.buildings.Any(b => b?.shell != null)) return;
            Require(Data.buildings.Length <= 64, "Too many building templates.");
            foreach (var b in Data.buildings)
                Require(b != null && Id(b.id) && NameValid(b.name) && b.shell != null && b.shell.Length <= 220 &&
                    b.parts != null && b.parts.Length <= 140 && b.shell.Concat(b.parts).All(p => p != null && Id(p.id)) &&
                    library.TryAdd(b.id, b), "Invalid building library.");
            foreach (var room in Data.rooms)
            {
                if (room.lots == null) continue;
                Require(room.lots.Length <= 24, $"Too many lots in {room.id}.");
                foreach (var lot in room.lots)
                    Require(lot != null && Id(lot.id) && lot.yaw is 0 or 90 or 180 or 270 &&
                        lot.pool != null && lot.pool.Length is > 0 and <= 16 &&
                        lot.pool.All(id => id != null && library.ContainsKey(id)), $"Invalid lot in {room.id}.");
            }
        }

        Building Pick(int seed, Room room, Lot lot)
        {
            uint pick = seed == 1 ? 0 : Roll(seed, "layout/" + room.id + "/" + lot.id) % (uint)lot.pool.Length;
            return library[lot.pool[pick]];
        }

        internal string Trade(Room room, Lot lot) => library.Count == 0 ? null : Pick(Seed, room, lot).name;

        // Derive the same street and northern permutations as Studio's generation.js. Market, Gate,
        // Checkpoint and Reservoir stay anchored. The five two-block streets move as pairs and the
        // four interchangeable northern middle rooms move individually. Hash keys: layout/district/i,
        // layout/street/i and layout/north/i.
        static readonly string[] Streets = { "forge", "vanguard", "merchant", "arcana", "divine" };
        static readonly string[] Middle = { "crossing", "forest", "sluice", "flooded" };

        static int[] StreetOrder(Room[] rooms, int seed)
        {
            var order = Enumerable.Range(0, rooms.Length).ToArray();
            if (seed == 1) return order;
            var pairs = Streets.Select(f => order.Where(i => rooms[i].faction == f).ToArray()).ToArray();
            if (pairs.All(p => p.Length == 2) && SameSize(rooms, pairs.SelectMany(p => p)))
            {
                var occupants = pairs.ToArray();
                for (int i = occupants.Length - 1; i > 0; i--)
                {
                    int pick = (int)(Roll(seed, "layout/district/" + i) % (uint)(i + 1));
                    (occupants[i], occupants[pick]) = (occupants[pick], occupants[i]);
                }
                for (int i = 0; i < pairs.Length; i++)
                {
                    int flip = (int)(Roll(seed, "layout/street/" + i) % 2);
                    for (int j = 0; j < 2; j++) order[pairs[i][j]] = occupants[i][j ^ flip];
                }
            }
            var quad = Middle.Select(id => Array.FindIndex(rooms, r => r.id == id)).ToArray();
            if (quad.All(i => i >= 0) && SameSize(rooms, quad))
            {
                var occupants = quad.ToArray();
                for (int i = occupants.Length - 1; i > 0; i--)
                {
                    int pick = (int)(Roll(seed, "layout/north/" + i) % (uint)(i + 1));
                    (occupants[i], occupants[pick]) = (occupants[pick], occupants[i]);
                }
                for (int i = 0; i < quad.Length; i++) order[quad[i]] = occupants[i];
            }
            return order;
        }

        static bool SameSize(Room[] rooms, IEnumerable<int> indices)
        {
            var first = rooms[indices.First()];
            return indices.All(i => rooms[i].width == first.width && rooms[i].depth == first.depth);
        }

        static Prop PlacePart(Lot lot, Prop part)
        {
            var obj = part.Copy();
            obj.id = obj.id.StartsWith("roof_", StringComparison.Ordinal)
                ? "roof_bld_" + lot.id + "__" + obj.id.Substring(5)
                : "bld_" + lot.id + "__" + obj.id;
            var (x,z) = lot.yaw switch
            {
                90 => (part.z, -part.x), 180 => (-part.x, -part.z), 270 => (-part.z, part.x),
                _ => (part.x, part.z)
            };
            obj.x = (float)Math.Round(lot.x + x, 5);
            obj.z = (float)Math.Round(lot.z + z, 5);
            obj.yaw = (lot.yaw + part.yaw) % 360;
            return obj;
        }

        Prop[] Populate(Room room, int seed)
        {
            bool replace = library.Count > 0 && room.lots?.Length > 0;
            var props = new List<Prop>(room.objects.Length);
            foreach (var prop in room.objects)
            {
                if (replace && (prop.id.StartsWith("bld_", StringComparison.Ordinal) ||
                    prop.id.StartsWith("roof_bld_", StringComparison.Ordinal))) continue;
                props.Add(prop.reward == null && prop.kind is not ("objective" or "enemy") ? prop : prop.Copy());
            }
            if (replace)
                foreach (var lot in room.lots)
                {
                    var selected = Pick(seed, room, lot);
                    foreach (var part in selected.shell.Concat(selected.parts)) props.Add(PlacePart(lot, part));
                }
            var eligible = new List<(Prop source, uint rank)>();
            foreach (var p in props)
            {
                if (p.reward == null) continue;
                p.inactive = true;
                string key = "loot/" + room.id + "/" + p.id;
                if (Roll(seed, key) % 100 < p.reward.chance) eligible.Add((p, Roll(seed, key + "/priority")));
            }
            int budget = room.budget ?? 512;
            foreach (var (source, _) in eligible.OrderByDescending(p => p.source.reward.Cost).ThenBy(p => p.rank))
                if (budget >= source.reward.Cost)
                {
                    source.inactive = false;
                    budget -= source.reward.Cost;
                }
            return props.ToArray();
        }

        // ---- Objective and encounter streams (mirror Studio rewards.js) ------------------------------
        static readonly string[] KeeperRooms = { "reservoir", "flooded", "kilns", "procession" };
        const int BeaconGoal = 4, ScoutCap = 2;
        static string RoleOf(Prop p) => p.id == "keeper" ? "keeper" : p.id.Split('_')[0];
        static int ChanceOf(Prop p) => p.id.StartsWith("guard_cmd", StringComparison.Ordinal) ? 100 :
            RoleOf(p) switch { "guard" => 70, "ranged" => 60, "patrol" => 55, _ => 0 };
        static bool Northern(Room r) => (r.faction ?? "harvest") == "harvest" && r.id != "market";

        static void Expedition(Room[] rooms, int seed, string start)
        {
            var present = KeeperRooms.Where(id => rooms.Any(r => r.id == id)).ToArray();
            string keeper = present.Length == 0 ? null : present[(int)(Roll(seed, "objective/keeper") % (uint)present.Length)];
            var beacons = BeaconSites(rooms, seed);
            var outer = new HashSet<string>(rooms.First(r => r.id == start).exits.Select(e => e.to));
            foreach (var room in rooms)
            {
                foreach (var prop in room.objects)
                    if (prop.kind == "objective") prop.inactive = !(beacons.TryGetValue(room.id, out var id) && id == prop.id);
                ResolveEncounters(room, keeper, seed, outer.Contains(room.id));
            }
        }

        // Exactly four sites in four different rooms, at least two in northern Harvest rooms.
        static Dictionary<string, string> BeaconSites(Room[] rooms, int seed)
        {
            var sites = new List<(Room room, Prop prop, uint rank, int index)>();
            foreach (var room in rooms)
                foreach (var prop in room.objects)
                    if (prop.kind == "objective")
                        sites.Add((room, prop, Roll(seed, "objective/" + room.id + "/" + prop.id), sites.Count));
            sites.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : a.index.CompareTo(b.index));
            var chosen = new Dictionary<string, string>();
            bool Take((Room room, Prop prop, uint rank, int index) site)
            {
                if (chosen.Count >= BeaconGoal || chosen.ContainsKey(site.room.id)) return false;
                chosen.Add(site.room.id, site.prop.id);
                return true;
            }
            int north = 0;
            foreach (var site in sites)
                if (north < 2 && Northern(site.room) && Take(site)) north++;
            foreach (var site in sites) Take(site);
            return chosen;
        }

        static void ResolveEncounters(Room room, string keeper, int seed, bool outer)
        {
            var enemies = room.objects.Where(o => o.kind == "enemy").ToList();
            if (enemies.Count == 0) return;
            string Key(Prop o) => "encounter/" + room.id + "/" + o.id;
            var active = new HashSet<Prop>();
            foreach (var o in enemies)
            {
                if (o.id == "keeper")
                {
                    if (room.id == keeper) active.Add(o);
                    continue;
                }
                if (Roll(seed, Key(o)) % 100 < ChanceOf(o)) active.Add(o);
            }
            var guards = enemies.Where(o => RoleOf(o) == "guard").ToList();
            bool guarded = room.objects.Any(o => o.reward?.role == "guarded" && !o.inactive);
            if ((guarded || KeeperRooms.Contains(room.id)) && guards.Count > 0 && !guards.Any(active.Contains))
            {
                var best = guards[0];
                uint low = Roll(seed, Key(best) + "/priority");
                foreach (var o in guards)
                {
                    uint rank = Roll(seed, Key(o) + "/priority");
                    if (rank < low) { best = o; low = rank; }
                }
                active.Add(best);
            }
            if (outer)
            {
                var order = active.Where(o => o.id != "keeper")
                    .OrderBy(o => RoleOf(o) == "guard" ? 0 : 1)
                    .ThenBy(o => Roll(seed, Key(o) + "/priority"))
                    .ThenBy(o => enemies.IndexOf(o)).ToList();
                foreach (var o in order.Skip(ScoutCap)) active.Remove(o);
            }
            foreach (var o in enemies) o.inactive = !active.Contains(o);
        }

        public HarvestDesign ForSeed(int seed)
        {
            seed = Math.Max(1, seed & int.MaxValue);
            if (seed == Seed) return this;
            var oldOrder = StreetOrder(Data.rooms, Seed);
            var order = StreetOrder(Data.rooms, seed);
            var names = new Dictionary<string, string>();
            var rooms = Data.rooms.Select(r => r.Copy()).ToArray();
            for (int i = 0; i < rooms.Length; i++) names.Add(rooms[oldOrder[i]].id, rooms[order[i]].id);
            for (int i = 0; i < rooms.Length; i++)
            {
                var occupant = rooms[order[i]];
                occupant.exits = Data.rooms[oldOrder[i]].exits.Select(e => new Exit
                    { side = e.side, width = e.width, offset = e.offset, to = names[e.to] }).ToArray();
                occupant.elevation = Data.rooms[oldOrder[i]].elevation;
                occupant.objects = Populate(occupant, seed);
            }
            Expedition(rooms, seed, Data.start);
            return new HarvestDesign(new FileData { version = Data.version, id = Data.id, name = Name,
                start = Data.start, palette = Data.palette, rooms = rooms, buildings = Data.buildings, seed = seed });
        }
    }
}
