using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashenfall.Core
{
    // Typed counters for Bingo, bounties and the seeded Elixir jackpot source.
    // Never match progress using a localized label. Persisted IDs are append-only.
    public enum VaultProgressKind
    {
        Kills, Champions, Guardians, Chests, WoodenChests, OrnateChests, GildedChests,
        LivingChests, AltarChests, CoinPiles, VaultOres, SpawnersShattered, SpawnersFizzled,
        Updrafts, DungeonDoors, PatronBlessings, Objectives, Extractions, ChallengeRooms, OmegaRooms
    }

    public enum CompletionCrateTier { Standard, Gilded, Omega }

    [Serializable]
    public class BingoTileState
    {
        public VaultProgressKind Kind;
        public string Label;
        public int Progress, Target = 1;
        public bool Complete => Target > 0 && Progress >= Target;
    }

    [Serializable]
    public class BingoCardState
    {
        public int Seed;
        // Row major from top left. Game fills all nine cells when the run starts.
        public BingoTileState[] Tiles = new BingoTileState[GameLimits.BingoSide * GameLimits.BingoSide];
        public int CompletedLines; // Rows, columns and both diagonals.

        public BingoCardState()
        {
            for (int i = 0; i < Tiles.Length; ++i) Tiles[i] = new BingoTileState();
        }
    }

    [Serializable]
    public class BountyData
    {
        public VaultProgressKind Kind;
        public string Label;
        public int Progress, Target = 1;
        public int RewardGold, RewardExperience;
        public bool Claimed;
        public bool Claimable => !Claimed && Target > 0 && Progress >= Target;
    }

    [Serializable]
    public class VaultRunSummaryData
    {
        public int Seed;
        public VaultObjectiveKind Objective;
        public bool ObjectiveComplete, Extracted, TimedOut;
        public float ElapsedSeconds, RemainingSeconds;
        public int Kills, Champions, ChestsOpened, SpawnersShattered, Gold, Experience;
        public int BingoLines;
        public CompletionCrateTier CrateTier;
        public bool CrateEarned, CrateClaimed;
        public int ExtractionBonusXp;
    }

    public sealed class PlunderFeedEntry
    {
        public string Label;
        public int Amount;
        public Color Color = Color.white;
        public float RemainingSeconds = 2.4f;
    }

    // Game owns this transient view. The layout holds goals, the hero holds bounties
    // and HunterFilter, and the summary may outlive the active run.
    public sealed class VaultUiData
    {
        public float RemainingSeconds, HunterSeconds;
        public int ObjectiveProgress, ObjectiveGoal;
        public bool ObjectiveComplete;
        public int[] ScavengerCounts = new int[GameLimits.ScavengerItems];
        public List<HunterBeaconData> Beacons = new();
        public BingoCardState Bingo;
        public VaultRunSummaryData Summary;
        public List<PlunderFeedEntry> PlunderFeed = new();
    }

    // Game validates requests against the current session. Bounties use zero-based
    // indices on CharacterState.Bounties. Open panels via the usual PanelRequested.
    public sealed class VaultUiActions
    {
        public Action<SkillSlot, SkillId, SupportGemId> EquipAbility;
        public Action<int, int> SelectCrystal; // Theme, objective. -1 rolls that selection.
        public Action HunterPulse, CycleHunterFilter;
        public Action<int> ClaimBounty, RerollBounty;
        public Action ClaimCrate, ContinueSummary;
    }
}
