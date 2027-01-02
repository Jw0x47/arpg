using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashenfall.Core
{
    public enum WaystoneModifier { MonsterLife, MonsterDamage, MonsterSpeed, ExtraElites, ReducedRecovery, ElementalHazards }

    [Serializable]
    public class WaystoneData
    {
        public int Seed;
        public int Tier = 1;
        public List<WaystoneModifier> Modifiers = new();
        public float ItemQuantityPercent;
        public float ItemRarityPercent;
    }

    public enum RoomType { Entrance, Hall, Crypt, Balcony, Bridge, Secret, Boss }
    public enum ConnectionType { Passage, Stairs, Bridge, SecretWall, BossGate }

    [Serializable]
    public class RoomData
    {
        public RoomType Type;
        public Vector3 Center; // World coordinates at walkable floor height.
        public Vector3 Size;

        // Entry is (0,0). Grid +X east maps to world +X, grid +Y north to world +Z.
        // Both endpoints flag their exits. Connections still provide the actual room indices.
        public Vector2Int GridCoord;
        public VaultRoomTier Tier;
        public VaultRoomTemplate Template;
        public CompassDirection CompassExits;
    }

    [Serializable]
    public struct RoomConnection
    {
        public int From, To; // Indices into Rooms.
        public ConnectionType Type;
        public Vector3 Start, End;
        public float PassageWidth; // Optional authored width. Zero preserves legacy navigation.
        public bool PassageAlongZ;
    }

    [Serializable]
    public class MonsterSpawnData
    {
        public Vector3 Position;
        public MonsterArchetype Archetype;
        public MonsterRank Rank;
        public BossId Boss; // Only used at Boss rank.
        public List<EliteAffix> Affixes = new();
    }

    [Serializable]
    public class DungeonLayoutData
    {
        public int Seed;
        public ActId Act;
        public int Floor = 1;
        public WaystoneData Waystone; // Only used in AstralRift.
        public Vector3 PlayerSpawn, Exit, BossSpawn;
        public List<RoomData> Rooms = new();
        public List<RoomConnection> Connections = new();
        public List<MonsterSpawnData> Spawns = new();

        // Opt in explicitly. Old layouts have no vault objectives even though the enum defaults to Monoliths.
        public bool IsVault;
        public bool IsHarvest;
        public List<PoiData> Pois = new();
        public List<SpawnerData> Spawners = new();
        public List<VaultChestData> Chests = new();
        public List<UpdraftPadData> Updrafts = new();
        public List<DungeonDoorData> DungeonDoors = new();
        public List<PatronAltarData> Altars = new();
        public List<ObjectivePropData> ObjectiveProps = new();
        public VaultObjectiveKind Objective;
        public int ElixirGoal = 100;
        public VaultProgressKind ElixirJackpot;
        public int[] ScavengerNeeds = new int[GameLimits.ScavengerItems]; // Indexed by ScavengerItemId.
        public VaultTheme Theme;
        public int CrystalTier = 1;
        public List<WaystoneModifier> Modifiers = new();
    }
}
