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
                Require(b != null && Id(b.id) && NameValid(b.name) && b.shell != null && b.shell.Length <= 128 &&
                    b.parts != null && b.parts.Length <= 96 && b.shell.Concat(b.parts).All(p => p != null && Id(p.id)) &&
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
            uint pick = seed == 1 ? 0 : Roll(seed, room.id + "/" + lot.id) % (uint)lot.pool.Length;
            return library[lot.pool[pick]];
        }

        internal string Trade(Room room, Lot lot) => library.Count == 0 ? null : Pick(Seed, room, lot).name;

        // Derive the same two-by-five street permutation as Studio. The north side
        // remains anchored. Only pairs with interchangeable sizes can move.
        static int[] StreetOrder(Room[] rooms, int seed)
        {
            var order = Enumerable.Range(0, rooms.Length).ToArray();
            if (seed == 1) return order;
            string[] factions = { "forge", "vanguard", "merchant", "arcana", "divine" };
            var pairs = factions.Select(f => order.Where(i => rooms[i].faction == f).ToArray()).ToArray();
            if (pairs.Any(p => p.Length != 2)) return order;
            var first = rooms[pairs[0][0]];
            if (pairs.SelectMany(p => p).Any(i => rooms[i].width != first.width || rooms[i].depth != first.depth)) return order;
            var occupants = pairs.ToArray();
            for (int i = occupants.Length - 1; i > 0; i--)
            {
                int pick = (int)(Roll(seed, "district/" + i) % (uint)(i + 1));
                (occupants[i], occupants[pick]) = (occupants[pick], occupants[i]);
            }
            for (int i = 0; i < pairs.Length; i++)
            {
                int flip = (int)(Roll(seed, "street/" + i) % 2);
                for (int j = 0; j < 2; j++) order[pairs[i][j]] = occupants[i][j ^ flip];
            }
            return order;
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
                props.Add(prop.reward == null ? prop : prop.Copy());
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
                string key = room.id + "/" + p.id;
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
                occupant.objects = Populate(occupant, seed);
            }
            return new HarvestDesign(new FileData { version = Data.version, id = Data.id, name = Name,
                start = Data.start, palette = Data.palette, rooms = rooms, buildings = Data.buildings, seed = seed });
        }
    }
}
