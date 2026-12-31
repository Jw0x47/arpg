using UnityEngine;

namespace Ashenfall.Core
{
    // Game publishes once per pulse. World supplies beacon candidates to Game.
    public struct HunterPulseEvent
    {
        public Vector3 Origin;
        public HunterFilter Filter;
        public float Duration; // Seconds
    }

    // World -> Game on use or contact. Index addresses ObjectiveProps for objective
    // props/portal, Updrafts, DungeonDoors, Altars or Pois (hourglass), -1 for the
    // hub table. Chest/coin/ore and cage outcomes use their own events below.
    public struct VaultInteractionEvent
    {
        public VaultInteractionKind Kind;
        public int Index;
        public Vector3 Position;
    }

    public enum SpawnerEventKind { Activated, Wave, Shattered, Fizzled }

    // World owns the cage, delegates actual monster spawns to AI and publishes
    // exactly one terminal event. Only Shattered grants the direct-break bonus.
    public struct SpawnerEvent
    {
        public int SpawnerIndex;
        public SpawnerEventKind Kind;
        public int WavesRemaining;
        public Vector3 Position;
    }

    // World -> Game once per consumed source, not once per dropped item. Game
    // resolves rewards and tracks progress. LootDroppedEvent still describes gear.
    public struct VaultLootEvent
    {
        public VaultInteractionKind Kind; // Chest, CoinPile or VaultOre
        public int Index; // Chests for Chest, Pois for CoinPile or VaultOre.
        public VaultChestKind ChestKind; // Chest only.
        public Vector3 Position;
    }

    // One cosmetic token arrival. Rewards are already committed by VaultLootEvent.
    public struct PlunderPopEvent
    {
        public Vector3 Position;
        public float Pitch; // 1.00 to 1.36 within a fountain.
    }

    // Game publishes the following notifications after applying changes. Reference
    // payloads belong to the session and are read-only to listeners.
    public struct ObjectiveProgressEvent
    {
        public VaultObjectiveKind Objective;
        public int Progress, Goal;
        public bool Complete; // May still be false at Goal until turn-in.
    }

    public struct BingoUpdatedEvent
    {
        public BingoCardState Card;
    }

    public enum BountyEventKind { Rolled, Progressed, Claimed, Rerolled }

    public struct BountyEvent
    {
        public int Index;
        public BountyEventKind Kind;
        public BountyData Bounty;
    }

    // One per resolved run. Inspect Summary.Extracted and Summary.CrateEarned
    // before presenting rewards, including when the timer expired.
    public struct VaultCompletedEvent
    {
        public VaultRunSummaryData Summary;
    }
}
