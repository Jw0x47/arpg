using System;
using Ashenfall.Core;
using UnityEngine;
using static UnityEngine.Vector3;
using static Ashenfall.Core.VaultRoomTier;
using static Ashenfall.Core.VaultRoomTemplate;
using static Ashenfall.Core.VaultChestKind;

namespace Ashenfall.World
{
    public static partial class DungeonGenerator3D
    {
        // Keep campaign/rift save travel and their gate contracts separate from timed runs.
        public static DungeonLayoutData GenerateVault(int seed, VaultObjectiveKind? objective = null,
            ActId act = ActId.AstralRift, int floor = 1, WaystoneData waystone = null)
        {
            if (act <= ActId.Sanctuary || act > ActId.AstralRift) throw new ArgumentOutOfRangeException(nameof(act));
            if (floor < 1 || floor > 2) throw new ArgumentOutOfRangeException(nameof(floor));
            if (waystone != null && (waystone.Tier < 1 || waystone.Tier > GameLimits.MaxTier))
                throw new ArgumentOutOfRangeException(nameof(waystone));
            var r = new DeterministicRng(seed);
            var roll = (VaultObjectiveKind)r.Range(0,5);
            var map = new DungeonLayoutData
            {
                IsVault = true, Seed = seed, Act = act, Floor = floor, Objective = objective ?? roll,
                Waystone = act == ActId.AstralRift ? waystone ?? new WaystoneData { Seed = seed } : null,
                PlayerSpawn = back * 3, Exit = back * 10, ElixirGoal = 100,
                ElixirJackpot = new[] { VaultProgressKind.Kills, VaultProgressKind.Chests,
                    VaultProgressKind.CoinPiles, VaultProgressKind.VaultOres, VaultProgressKind.Champions }[r.Range(0,5)]
            };
            for (int i = 0; i < map.ScavengerNeeds.Length; ++i) map.ScavengerNeeds[i] = r.Range(1,3);

            int mirror = r.Chance(.5f) ? 1 : -1;
            int common = r.Range(0,4), challenge = r.Range(0,3), omega = r.Range(0,3);
            void Room(int x, int z, VaultRoomTier tier)
            {
                var grid = new Vector2Int(mirror*x,z);
                var room = new RoomData
                {
                    GridCoord = grid, Size = new Vector3(40,24,40), Center = new Vector3(grid.x*56,0,z*56),
                    Type = tier == Entry ? RoomType.Entrance : tier == Boss ? RoomType.Boss : RoomType.Hall,
                    Tier = tier, Template = tier switch
                    {
                        Common => (VaultRoomTemplate)(common++ % 4),
                        Challenge => ForgeFoundry + challenge++ % 3,
                        Omega => SkyForgeOmega + omega++ % 3,
                        Boss => CitadelAmphitheater,
                        _ => SunkenCistern
                    }
                };
                // Connect every shared edge once. Secondary branches can close additional loops.
                for (int i = 0; i < map.Rooms.Count; ++i)
                {
                    var other = map.Rooms[i];
                    var delta = grid - other.GridCoord;
                    if (delta.sqrMagnitude != 1) continue;
                    var dir = new Vector3(delta.x,0,delta.y);
                    other.CompassExits |= Compass(delta);
                    room.CompassExits |= Compass(-delta);
                    map.Connections.Add(new RoomConnection { From = i, To = map.Rooms.Count,
                        Start = other.Center + dir*20, End = room.Center - dir*20, Type = ConnectionType.Passage });
                }
                map.Rooms.Add(room);
            }

            Room(0,0,Entry);
            Room(0,1,Common);
            Room(1,1,Common);
            Room(1,2,Challenge);
            Room(0,2,Common);
            Room(-1,1,Common);
            Room(-1,r.Chance(.5f) ? 0 : 2,Challenge);
            Room(2,1,Omega);
            if (r.Chance(.5f)) Room(-2,1,Omega);
            Room(r.Chance(.5f) ? 0 : 1,3,Boss);

            for (int i = 0; i < map.Rooms.Count; i++) Populate(map,i,r);
            int[] sanctuaries = { 1,2,4,5 };
            for (int i = 0; i < sanctuaries.Length; i++)
            {
                int room = sanctuaries[i];
                map.Altars.Add(new PatronAltarData { RoomIndex = room, Patron = (PatronId)i,
                    Position = map.Rooms[room].Center + new Vector3(-16,6.5f,-7), RequiredKills = 3 + i });
            }
            SideDungeon(map,3,-6,r);
            SideDungeon(map,6,13,r);
            Objectives(map,r);
            return map;
        }

        static CompassDirection Compass(Vector2Int d) => d.x > 0 ? CompassDirection.East :
            d.x < 0 ? CompassDirection.West : d.y > 0 ? CompassDirection.North : CompassDirection.South;

        static void Populate(DungeonLayoutData map, int i, DeterministicRng r)
        {
            var room = map.Rooms[i];
            bool challenge = room.Tier == Challenge, jackpot = room.Tier == Omega;
            var c = room.Center;
            void Pad(float x, float z) => map.Updrafts.Add(new UpdraftPadData
                { RoomIndex = i, Position = c + new Vector3(x,0,z) });
            Pad(11,-9);
            if (room.Tier == Boss) Pad(-12.5f,9);
            bool combat = challenge || room.Tier == Common;
            int count = challenge ? 8 : jackpot ? r.Range(6,9) : r.Range(5,8);
            Vector3[] spots =
            {
                new(6,0,-6), new(-12,-6,8), new(16,6.5f,7), new(-9,13,17),
                new(16,13,-8), new(-16,6.5f,9), new(7,-6,-12), new(-16,13,-8)
            };
            // The upper gardens grow along the two boughs at the western end of the bridge.
            if (room.Template == LivingCanopyOmega)
            {
                spots[3] = new Vector3(-11,13,-2);
                spots[4] = new Vector3(-6,13,-2);
                spots[5] = new Vector3(-16,13,-2);
            }
            if (room.Template == SkyForgeOmega)
            {
                spots[3] = new Vector3(-4,13,-2);
                spots[4] = new Vector3(4,13,-2);
                spots[5] = new Vector3(8,13,-2);
            }
            for (int j = 0; j < count; j++)
            {
                var pos = c + spots[j];
                // Vary the approach along each gallery without leaving its walkable footprint.
                if (j == 2) pos.z += r.Range(0,4);
                if (j == 7) pos.z -= r.Range(0,3);
                if (j == 1) pos.z += r.Range(-2,2);
                if (j == 6) pos.x += r.Range(-2,3);
                bool cage = combat && (j == 0 || j == 1 || challenge && (j == 2 || j == 4));
                var kind = cage ? PoiKind.Combat : PoiKind.Treasure;
                if (room.Template == MotherlodeOmega) kind = j%2 == 0 ? PoiKind.VaultOre : PoiKind.CoinPile;
                else if (!jackpot && !challenge)
                {
                    if (j == 3) kind = PoiKind.CoinPile;
                    if (j == 4) kind = i == 2 || i == 5 ? PoiKind.Hourglass : PoiKind.VaultOre;
                }
                int index = map.Pois.Count;
                map.Pois.Add(new PoiData { RoomIndex = i, Position = pos, Kind = kind });
                if (cage)
                    map.Spawners.Add(new SpawnerData { RoomIndex = i, PoiIndex = index, Position = pos,
                        WaveBudget = challenge ? 3 : 2, WaveSize = challenge ? 4 : 3,
                        Champion = challenge || j == 1 || map.Waystone?.Modifiers.Contains(WaystoneModifier.ExtraElites) == true });
                if (!cage && kind != PoiKind.Treasure) continue;
                var chest = room.Template switch
                {
                    LivingCanopyOmega => Living,
                    SkyForgeOmega => j%2 == 0 ? Ornate : Gilded,
                    _ when challenge => j%2 == 0 ? Gilded : Ornate,
                    _ => (VaultChestKind)((i+j)%4)
                };
                map.Chests.Add(new VaultChestData { RoomIndex = i, Position = pos + (cage ? right*2.5f : zero),
                    Kind = chest, PoiIndex = index });
            }
        }

        static void SideDungeon(DungeonLayoutData map, int room, float y, DeterministicRng r)
        {
            int door = map.DungeonDoors.Count;
            var center = map.Rooms[room].Center + new Vector3(10,y,26);
            map.DungeonDoors.Add(new DungeonDoorData { RoomIndex = room, ChamberCenter = center, Position = center + back*6 });
            map.Spawners.Add(new SpawnerData { RoomIndex = room, Position = center, DungeonDoorIndex = door,
                Champion = true, WaveBudget = 3, WaveSize = 4 });
            int count = r.Range(3,6);
            for (int j = 0; j < count; j++)
            {
                var offset = Quaternion.Euler(0,(j-(count-1)*.5f)*45,0)*forward*4;
                map.Chests.Add(new VaultChestData { RoomIndex = room, Position = center + offset,
                    DungeonDoorIndex = door, Kind = j == 0 ? Altar : j%2 == 0 ? Ornate : Gilded });
            }
        }

        static void Objectives(DungeonLayoutData map, DeterministicRng r)
        {
            for (int i = 0; i < map.Altars.Count; ++i)
            {
                var altar = map.Altars[i];
                map.Chests.Add(new VaultChestData { RoomIndex = altar.RoomIndex, AltarIndex = i,
                    Position = altar.Position + back*3, Kind = Altar });
            }
            void Prop(int room, Vector3 offset, VaultInteractionKind kind, int waves = 0)
                => map.ObjectiveProps.Add(new ObjectivePropData { RoomIndex = room, Kind = kind,
                    Position = map.Rooms[room].Center + offset, DefenseWaves = waves });

            int boss = map.Rooms.Count-1;
            map.BossSpawn = map.Rooms[boss].Center;
            map.Spawns.Add(new MonsterSpawnData { Rank = MonsterRank.Boss, Boss = (BossId)((int)map.Act-1),
                Position = map.BossSpawn });
            Prop(0,map.Exit,VaultInteractionKind.ExtractionPortal);
            Prop(boss,zero,VaultInteractionKind.Guardian);
            switch (map.Objective)
            {
                case VaultObjectiveKind.Monoliths:
                case VaultObjectiveKind.Braziers:
                    bool defense = map.Objective == VaultObjectiveKind.Braziers;
                    int count = defense ? 3 : r.Range(3,6);
                    Vector3[] anchors = { new(0,0,9), new(8,-6,9), new(-16,13,6), new(-8,6.5f,-16), new(16,13,9) };
                    int start = r.Range(0,6);
                    for (int i = 0; i < count; i++)
                        Prop(1+(start+i)%6,anchors[i],defense ? VaultInteractionKind.Brazier : VaultInteractionKind.Monolith,
                            defense ? 2 : 0);
                    break;
                case VaultObjectiveKind.ElixirRush:
                    Prop(4,forward*8,VaultInteractionKind.Lodestone);
                    break;
                case VaultObjectiveKind.ScavengerHunt:
                    Prop(0,forward*8,VaultInteractionKind.ScavengerAltar);
                    break;
            }
        }
    }
}
