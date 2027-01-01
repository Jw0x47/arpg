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
            ActId act = ActId.AstralRift, int floor = 1, WaystoneData waystone = null, VaultTheme? theme = null)
        {
            if (act <= ActId.Sanctuary || act > ActId.AstralRift) throw new ArgumentOutOfRangeException(nameof(act));
            if (floor < 1 || floor > 2) throw new ArgumentOutOfRangeException(nameof(floor));
            if (waystone != null && (waystone.Tier < 1 || waystone.Tier > GameLimits.MaxTier))
                throw new ArgumentOutOfRangeException(nameof(waystone));
            var r = new DeterministicRng(seed);
            var roll = (VaultObjectiveKind)r.Range(0,5);
            var map = new DungeonLayoutData
            {
                IsVault = true, Seed = seed, Theme = theme ?? (VaultTheme)new DeterministicRng(seed ^ 0x6cab).Range(0,5),
                CrystalTier = waystone?.Tier ?? 1, Act = act, Floor = floor, Objective = objective ?? roll,
                Waystone = act == ActId.AstralRift ? waystone ?? new WaystoneData { Seed = seed } : null,
                PlayerSpawn = back * 3, Exit = back * 10, ElixirGoal = 100,
                ElixirJackpot = new[] { VaultProgressKind.OrnateChests, VaultProgressKind.Chests,
                    VaultProgressKind.CoinPiles, VaultProgressKind.VaultOres, VaultProgressKind.GildedChests,
                    VaultProgressKind.LivingChests }[r.Range(0,6)]
            };
            if (map.Waystone?.Modifiers != null) map.Modifiers.AddRange(map.Waystone.Modifiers);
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
            var plan = new VaultRoomCatalog(room);
            void Pad(Vector3 p) => map.Updrafts.Add(new UpdraftPadData { RoomIndex = i, Position = c+p });
            Pad(plan.Pad);
            if (room.Tier == Boss) Pad(plan.SecondPad);
            bool combat = challenge || room.Tier == Common;
            int count = challenge ? 8 : jackpot ? 6 : r.Range(5,8);
            for (int j = 0; j < count; j++)
            {
                var pos = c + plan.PoiClusters[j];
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
                if (kind is PoiKind.CoinPile or PoiKind.VaultOre)
                {
                    // Ore and coin nodes are individually addressable via PoiIndex.
                    map.Pois.Add(new PoiData { RoomIndex = i, Position = pos+right*1.6f, Kind = kind });
                    continue;
                }
                if (kind == PoiKind.Hourglass) continue;
                var chest = room.Template switch
                {
                    LivingCanopyOmega => Living,
                    SkyForgeOmega => j%2 == 0 ? Ornate : Gilded,
                    _ when challenge => j%2 == 0 ? Gilded : Ornate,
                    _ => (VaultChestKind)((i+j)%4)
                };
                int amount = jackpot || cage ? 2 : r.Range(2,5);
                for (int k = 0; k < amount; k++)
                {
                    var offset = right*(k%2 == 0 ? -1.05f : 1.05f) + forward*(k/2*1.5f+(cage ? 1.85f : 0));
                    map.Chests.Add(new VaultChestData { RoomIndex = i, Position = pos+offset,
                        Kind = chest, PoiIndex = index });
                }
                if (room.Tier == Entry || chest == Wooden) continue;
                int guards = challenge ? 3 : 2;
                for (int g = 0; g < guards; g++)
                {
                    var guardOffset = guards == 2
                        ? back * (g == 0 ? 1.65f : 2.5f) + right * (g == 0 ? -.25f : .25f)
                        : g switch
                        {
                            0 => back * 1.6f + right * -.3f,
                            1 => back * 2.45f,
                            _ => back * 1.6f + right * .3f
                        };
                    map.Spawns.Add(new MonsterSpawnData
                    {
                        Position = pos + guardOffset,
                        Archetype = g switch
                        {
                            0 => pos.y > 0 ? MonsterArchetype.Archer : MonsterArchetype.Hound,
                            1 => challenge ? MonsterArchetype.Brute : MonsterArchetype.ShieldKnight,
                            _ => MonsterArchetype.Revenant
                        }
                    });
                }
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
            for (int n = -1; n <= 1; n++)
                map.Chests.Add(new VaultChestData { RoomIndex = boss, GuardianLocked = true,
                    Position = map.BossSpawn + new Vector3(n*2.2f,0,11), Kind = Altar });
            Prop(0,map.Exit,VaultInteractionKind.ExtractionPortal);
            Prop(boss,zero,VaultInteractionKind.Guardian);
            switch (map.Objective)
            {
                case VaultObjectiveKind.Monoliths:
                case VaultObjectiveKind.Braziers:
                    bool defense = map.Objective == VaultObjectiveKind.Braziers;
                    int count = defense ? 3 : r.Range(3,6);
                    Vector3[] anchors = { new(-2.5f,0,-17), new(4,-6,9), new(-15,13,10), new(-15,6.5f,-2), new(15,13,10) };
                    int start = r.Range(0,6);
                    for (int i = 0; i < count; i++)
                        Prop(1+(start+i)%6,anchors[i],defense ? VaultInteractionKind.Brazier : VaultInteractionKind.Monolith,
                            defense ? 2 : 0);
                    break;
                case VaultObjectiveKind.ElixirRush:
                    Prop(4,back*16,VaultInteractionKind.Lodestone);
                    break;
                case VaultObjectiveKind.ScavengerHunt:
                    Prop(0,forward*8,VaultInteractionKind.ScavengerAltar);
                    break;
            }
        }
    }
}
