using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.World
{
    public static partial class DungeonGenerator3D
    {
        public const float PathWidth = 6;

        public static DungeonLayoutData Generate(ActId act, int floor, int seed, WaystoneData waystone = null)
        {
            bool rift = act == ActId.AstralRift;
            if (rift)
            {
                waystone ??= new WaystoneData { Seed = seed };
                seed = waystone.Seed;
                if (waystone.Tier < 1 || waystone.Tier > GameLimits.MaxTier)
                    throw new ArgumentOutOfRangeException(nameof(waystone));
            }
            if (act < ActId.Sanctuary || act > ActId.AstralRift)
                throw new ArgumentOutOfRangeException(nameof(act));
            if (!rift && act != ActId.Sanctuary && floor != 1 && floor != 2)
                throw new ArgumentOutOfRangeException(nameof(floor));

            var map = new DungeonLayoutData
            {
                Act = act, Seed = seed, Floor = rift || act == ActId.Sanctuary ? 1 : floor,
                Waystone = rift ? waystone : null
            };

            void Room(RoomType type, Vector3 center, float width, float depth)
                => map.Rooms.Add(new RoomData { Type = type, Center = center, Size = new Vector3(width, 10, depth) });

            if (act == ActId.Sanctuary)
            {
                Room(RoomType.Entrance, Vector3.zero, 32, 32);
                map.PlayerSpawn = new Vector3(0, 0, -7);
                map.Exit = new Vector3(0, 0, 11);
                return map;
            }

            var rand = new DeterministicRng(unchecked(seed ^ (int)act * 73129 ^ map.Floor * 1151));
            // Grow along cardinal axes. Every arm reserves a separate grid cell, including
            // the hidden room. Endpoints are the exact horizontal edges of the two decks.
            void Extend(int from, Vector3 dir, RoomType type, ConnectionType path, float rise, int width, int depth)
            {
                var parent = map.Rooms[from];
                var start = parent.Center + Vector3.Scale(parent.Size, dir) * .5f;
                var end = start + dir * rand.Range(9, 14) + Vector3.up * rise;
                map.Connections.Add(new RoomConnection
                {
                    From = from, To = map.Rooms.Count, Type = path, Start = start, End = end
                });
                Room(type, end + Vector3.Scale(new Vector3(width, 0, depth), dir) * .5f, width, depth);
            }

            Vector3 side = rand.Chance(.5f) ? Vector3.right : Vector3.left;
            var forward = Vector3.forward;
            float height = rand.Range(3, 6);
            Room(RoomType.Entrance, Vector3.zero, 14, 14);
            Extend(0, forward, RoomType.Hall, ConnectionType.Passage, 0, 22, 22);
            Extend(1, side, RoomType.Balcony, ConnectionType.Stairs, height, 14, 16);
            Extend(2, side, RoomType.Bridge, ConnectionType.Bridge, 0, 12, 12);
            Extend(3, forward, RoomType.Hall, ConnectionType.Stairs, -height, 22, 20);
            bool boss = rift || floor == 2;
            Extend(4, rand.Chance(.5f) ? side : forward, boss ? RoomType.Boss : RoomType.Hall,
                boss ? ConnectionType.BossGate : ConnectionType.Passage, 0, 28, 28);
            Extend(1, -side, RoomType.Crypt, ConnectionType.Stairs, -4, 16, 18);
            Extend(6, rand.Chance(.5f) ? -side : forward, RoomType.Secret, ConnectionType.SecretWall, 0, 12, 12);
            if (rand.Chance(.6f) || rift)
                Extend(4, -side, RoomType.Crypt, ConnectionType.Stairs, -3, 14, 14);

            map.PlayerSpawn = Vector3.back * 3;
            map.BossSpawn = map.Rooms[5].Center;
            map.Exit = map.BossSpawn + forward * 10;
            bool extra = waystone != null && rift && waystone.Modifiers.Contains(WaystoneModifier.ExtraElites);
            int difficulty = rift ? waystone.Tier + 6 : ((int)act - 1) * 2 + floor;

            void Spawn(int room, int x, int z, MonsterArchetype kind, MonsterRank rank = MonsterRank.Normal)
            {
                var unit = new MonsterSpawnData
                {
                    Position = map.Rooms[room].Center + new Vector3(x, 0, z),
                    Archetype = kind, Rank = rank
                };
                int count = rank switch
                {
                    MonsterRank.Champion => difficulty >= 5 ? 2 : 1,
                    MonsterRank.Rare => Mathf.Min(4, 2 + difficulty / 4),
                    _ => 0
                };
                while (unit.Affixes.Count < count)
                {
                    var affix = (EliteAffix)rand.Range(0, 9);
                    if (!unit.Affixes.Contains(affix)) unit.Affixes.Add(affix);
                }
                map.Spawns.Add(unit);
            }

            for (int i = 1; i < map.Rooms.Count; ++i)
            {
                if (i == 7 || (i == 5 && boss)) continue;
                if (i == 2)
                {
                    Spawn(i, -(int)side.x * 5, -2, MonsterArchetype.Archer);
                    Spawn(i, -(int)side.x * 5, 2, MonsterArchetype.Archer);
                }
                int size = i == 3 || i == 2 ? 2 : rand.Range(4, 7);
                for (int j = 0; j < size; j++)
                {
                    var rank = i == 4 && j == 0 ? MonsterRank.Rare :
                        (i == 1 && j < 2 || extra && j == 1) ? MonsterRank.Champion : MonsterRank.Normal;
                    Spawn(i, j % 3 * 3 - 3, j / 3 * 5 - 2, (MonsterArchetype)rand.Range(0, 12), rank);
                }
            }
            Spawn(rand.Chance(.5f) ? 6 : 4, 0, 4, MonsterArchetype.TreasureGoblin);
            if (boss) map.Spawns.Add(new MonsterSpawnData
            {
                Position = map.BossSpawn, Rank = MonsterRank.Boss, Boss = (BossId)((int)act - 1)
            });
            return map;
        }
    }
}
