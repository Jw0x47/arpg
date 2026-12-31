using System;
using UnityEngine;

namespace Ashenfall.Core
{
    [Flags]
    public enum CompassDirection { None = 0, North = 1, East = 2, South = 4, West = 8 }

    public enum VaultTheme { SunkenCrypts, FrostspireCaverns, CinderforgeFoundry, VerdantOvergrowth, AstralCitadel }
    public enum VaultRoomTier { Common, Challenge, Omega, Boss, Entry }
    public enum VaultRoomTemplate
    {
        SunkenCistern, CentralSpire, SplitCanyon, CitadelAmphitheater,
        ForgeFoundry, FrozenGauntlet, CursedOssuary,
        SkyForgeOmega, LivingCanopyOmega, MotherlodeOmega
    }

    public enum PoiKind { Combat, Treasure, CoinPile, VaultOre, Hourglass }
    public enum VaultChestKind { Wooden, Ornate, Gilded, Living, Altar }
    public enum VaultObjectiveKind { Monoliths, Braziers, ElixirRush, ScavengerHunt, GuardianHunt }
    public enum ScavengerItemId { CrimsonGoblet, GildedIdol, LivingSpore, ChampionCrest }
    public enum PatronId { Ember, Rime, Storm, Void }
    public enum HunterFilter { All, Objectives, Ornate, Gilded, Living, Spawners }

    // Shared by interaction requests and Hunter markers. Entry extraction and the
    // Lodestone are distinct so Game can enforce their different completion rules.
    public enum VaultInteractionKind
    {
        Poi, Chest, Spawner, CoinPile, VaultOre, Hourglass, Updraft, DungeonDoor, PatronAltar,
        Monolith, Brazier, Lodestone, ScavengerAltar, Guardian, ExtractionPortal, BountyTable, VaultPortal
    }

    // Generation data only. World owns runtime state (opened, broken, active, etc.).
    // Positions are world-space floor anchors in metres, +Y up. All indices refer to
    // the matching list on DungeonLayoutData, zero based and stable for one layout.
    [Serializable]
    public class PoiData
    {
        public int RoomIndex;
        public Vector3 Position;
        public PoiKind Kind;
    }

    [Serializable]
    public abstract class VaultPlacementData
    {
        public int RoomIndex;
        public Vector3 Position;
        public int PoiIndex = -1; // -1 for a standalone placement.
    }

    [Serializable]
    public class SpawnerData : VaultPlacementData
    {
        public float ActivationRadius = 12; // 3D distance, not horizontal range.
        public int WaveBudget = 1, WaveSize = 3;
        public bool Champion;
        public int DungeonDoorIndex = -1; // Nonnegative cages wait for their door to open.
    }

    [Serializable]
    public class VaultChestData : VaultPlacementData
    {
        public VaultChestKind Kind;
        // Set at most one lock. -1 means no corresponding prerequisite.
        public int DungeonDoorIndex = -1, AltarIndex = -1;
        public bool GuardianLocked; // Guardian Hoard, unlocked on boss defeat.
    }

    [Serializable]
    public class UpdraftPadData : VaultPlacementData
    {
        public float LaunchHeight = 13; // Rise above Position.y in metres.
    }

    [Serializable]
    public class DungeonDoorData : VaultPlacementData
    {
        public Vector3 ChamberCenter;
    }

    [Serializable]
    public class PatronAltarData : VaultPlacementData
    {
        public PatronId Patron;
        public int RequiredKills = 3;
    }

    [Serializable]
    public class ObjectivePropData : VaultPlacementData
    {
        // Monolith, Brazier, Lodestone, ScavengerAltar, Guardian or ExtractionPortal.
        public VaultInteractionKind Kind;
        public int DefenseWaves; // Brazier only. Game enables the Lodestone at ElixirGoal.
    }

    [Serializable]
    public class HunterBeaconData
    {
        public Vector3 Position; // World-space label anchor. UI computes distance and elevation from the player.
        public VaultInteractionKind Kind;
        public VaultChestKind ChestKind; // Chest only.
        public string Label;
    }
}
