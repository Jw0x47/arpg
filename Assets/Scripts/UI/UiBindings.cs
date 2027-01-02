using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.UI
{
    public enum MapSymbol { Enemy, Elite, Boss, Loot, Shrine, Waypoint, Merchant, Chest, Exit }

    public struct UiMarker
    {
        public Vector3 Position;
        public MapSymbol Symbol;
        public string Label; // Optional world-space nameplate.
        public Rarity Rarity;
    }

    public sealed class UiNode
    {
        public int Id;
        public Vector2 Position; // Graph coordinates, +Y up. Auto-fitted.
        public string Name, Description;
        public int[] Neighbors = Array.Empty<int>();
        public KeystoneId? Keystone;
        public bool Allocated, Available;
    }

    public sealed class UiEnemy
    {
        public string Name;
        public MonsterRank Rank;
        public float Life, MaxLife;
        public int Phase;
        public IReadOnlyList<EliteAffix> Affixes;
    }

    // Keep a single instance per session. Game owns state and refreshes dynamic values.
    public sealed class UiData
    {
        public VaultUiData Vault = new();
        public ExpeditionJournal Journal;
        public GameState State;
        public CharacterState Hero;
        public StatBlock Stats = StatBlock.Baseline;
        public OptionsData Options = new();
        public SaveData[] Saves = new SaveData[GameLimits.SaveSlots];
        public string[] SaveErrors = new string[GameLimits.SaveSlots];
        public SharedStashData Stash = new();
        public Camera Camera;
        public DungeonLayoutData Layout;
        public HarvestDesign Harvest;
        public readonly List<Vector3> ExtractionPoints = new();
        public UiEnemy Target;
        public List<UiMarker> Markers = new();
        public List<UiNode> Nodes = new();
        public List<ItemData> Stock = new();
        public Func<ItemData, int> BuyPrice, SellPrice;
        public Func<Slot, int> GamblePrice;
        public Func<LegendaryPower, string> PowerDescription;
        public string Objective, AreaName, Prompt, Status, ExpeditionName;
        public string[] DistrictNames, DistrictFactions;
        public bool Away;
        public float DistrictSeconds;
        public int RunFinds, RunKills;
        public string Contract, RunFailure;
        public Vector3 ReturnPoint;
        public float ExperienceFraction, RiftProgress; // [0,1]
        public float[] Cooldowns = new float[6], CooldownDurations = new float[6]; // Seconds
        public int[] FlaskCapacity = new int[5];
    }

    // Slot, tab, bag, stock and waystone indices are zero based. A null seed means random.
    // Handlers validate requests against live game state and report outcomes via Notify.
    public sealed class UiActions
    {
        public VaultUiActions Vault = new();
        public Action<PanelId> PanelRequested;
        public Action<int, string, bool, int?> Create;
        public Action<int> Load, Delete;
        public Action<OptionsData> ApplyOptions;
        public Action OpenVault, Respawn, ReturnToTitle, ContinueVictory, Quit, Save;
        public Action SalvageJunk, UpgradeSalvageTool;
        // Optional Harvest salvage hooks. The inventory degrades gracefully while any of these are null.
        public Func<BulkSalvageRule, SalvagePreview> PreviewHarvestBulk;
        public Action<BulkSalvageRule> HarvestBulkSalvage;
        public Action UndoHarvestSalvage;
        public Action<int> SetSalvageSpec, HarvestSalvageGear; // spec 1..3 / bag index
        public Func<string> HarvestUndoLabel; // Null or empty when nothing can be undone.
        public Action<int> ImproveAttribute, MakeRecipe;
        public Action<bool> DrinkRemedy;
        public Action<int> Equip, Salvage, Buy, Sell, OpenRift, RerollWaystone, CraftWaystone, ToggleLock;
        public Action<Rarity> SellBulk, SalvageBulk;
        public Action<Slot> Unequip, Gamble;
        public Action<int, CurrencyOrbId, EssenceType> Craft;
        public Action<int, int> Deposit, Withdraw; // tab, item index
        public Action<SkillSlot, SkillId> Socket;
        public Action<SkillSlot, SupportGemId> Link, Unlink;
        public Action<SkillId> LearnSkill;
        public Action<SupportGemId> LearnSupport;
        public Action<int> Allocate;
        public Action<ActId> Travel;
    }
}
