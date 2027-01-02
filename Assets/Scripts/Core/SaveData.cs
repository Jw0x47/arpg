using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashenfall.Core
{
    public static class GameLimits
    {
        public const int SaveSlots = 3, EquipmentSlots = 10, BagSize = 60, StashTabs = 3;
        public const int BaseBagSize = 20;
        public const float BasePickupRadius = 1.35f;
        public const int SkillSlots = 6, SupportsPerSkill = 3, Flasks = 5, CurrencyTypes = 7;
        public const int BingoSide = 3, BountySlots = 3, ScavengerItems = 4;
        public const int VaultSeconds = 15 * 60, HourglassSeconds = 90, HunterPulseSeconds = 10;
        public const int MaxLevel = 50, PassiveNodes = 48, MaxTier = 15;
    }

    [Serializable]
    public class AffixData
    {
        public string Name;
        public StatId Stat;
        public float Value;
        public int Tier = 1;
        public bool IsPrefix;
    }

    [Serializable]
    public class ItemData
    {
        // A nonempty, stable instance ID is mandatory. JsonUtility can materialize null array
        // entries as default objects, so always use IsEmpty for fixed equipment slots.
        public string Id;
        public string Name;
        public string Lore;
        public string SetId;
        public Slot Slot;
        public Rarity Rarity;
        public WeaponType Weapon;
        public int Level = 1;
        public int Sockets;
        public StatBlock BaseStats;
        public List<AffixData> Affixes = new();
        public List<LegendaryPower> Powers = new();
        public bool Locked;

        public static bool IsEmpty(ItemData item) => item == null || string.IsNullOrEmpty(item.Id);

        public StatBlock TotalStats()
        {
            var result = BaseStats;
            foreach (var affix in Affixes) result.Add(affix.Stat, affix.Value);
            return result;
        }
    }

    [Serializable]
    public class GemLinkState
    {
        public bool HasSkill;
        public SkillId Skill;
        public List<SupportGemId> Supports = new();

        public bool TryLink(SupportGemId support)
        {
            if (!HasSkill || Supports.Count >= GameLimits.SupportsPerSkill || Supports.Contains(support))
                return false;
            Supports.Add(support);
            return true;
        }
    }

    [Serializable]
    public class CharacterState
    {
        public string Name;
        public bool Hardcore;
        public bool IsDead;
        public int Level = 1;
        public long Experience;
        public int PassivePoints;
        public List<int> PassiveNodes = new();
        public List<KeystoneId> Keystones = new();
        public StatBlock BaseStats = StatBlock.Baseline;
        public float Life = 100, Mana = 50, Ward;
        public int Gold, Scrap, ArcaneDust, VeiledCrystals;
        public int DistrictRoll, ExpeditionsWon, SalvageSpec;
        public int[] Attributes = new int[6];
        public int[] Practice = new int[4];
        public int[] FactionSeals = new int[6];
        public int Manuals, Tonics, Elixirs;
        public int AttributeBudget => 3 + Level - 1 + Manuals;

        // A separate pocket grows with the gear bag. Older saves start empty.
        public int BentNails, TornCloth, BrokenGlass, SalvageTier;
        public int JunkCount => BentNails + TornCloth + BrokenGlass;
        public int[] Currency = new int[GameLimits.CurrencyTypes];
        public ItemData[] Equipment = new ItemData[GameLimits.EquipmentSlots];
        public List<ItemData> Inventory = new();
        public List<WaystoneData> Waystones = new();
        public List<SkillId> Skills = new();
        public List<SupportGemId> Supports = new();
        public GemLinkState[] SkillBar = new GemLinkState[GameLimits.SkillSlots];
        public int[] FlaskCharges = new int[GameLimits.Flasks];
        public LootFilterLevel LootFilter;
        public ActId Act;
        public int Floor = 1;
        public List<ActId> Waypoints = new();
        public List<BossId> DefeatedBosses = new();
        public List<string> CompletedQuests = new();

        // Per hero, across runs. Empty on pre-vault saves until the first table roll.
        public List<BountyData> Bounties = new();
        public int BountyRoll;
        public HunterFilter HunterFilter;
        public int VaultRoll;
        // Persist an earned crate until claim, and overflow gear until the bag has room.
        public VaultRunSummaryData PendingVaultSummary;
        public List<ItemData> PendingItems = new();

        // -1 asks the Vault Altar to roll this selection from the expedition seed.
        public int SelectedVaultTheme = -1;
        public int SelectedVaultObjective = -1;

        public CharacterState()
        {
            for (int i = 0; i < SkillBar.Length; ++i) SkillBar[i] = new GemLinkState();
        }

        public int BagCapacity()
        {
            var bag = Equipment[(int)Slot.Bag];
            return ItemData.IsEmpty(bag) ? GameLimits.BaseBagSize : BagCapacity(bag);
        }

        public static int BagCapacity(ItemData bag) =>
            Mathf.Clamp(GameLimits.BaseBagSize + Mathf.RoundToInt(bag.TotalStats().InventorySlots),
                GameLimits.BaseBagSize, GameLimits.BagSize);

        public bool HasPower(LegendaryPower power)
        {
            foreach (var item in Equipment)
                if (!ItemData.IsEmpty(item) && item.Powers.Contains(power)) return true;
            return false;
        }

        public void EnsureArrays()
        {
            static void Ensure<T>(ref T[] array, int size)
            {
                if (array == null) array = new T[size];
                else if (array.Length < size) Array.Resize(ref array, size);
            }
            Ensure(ref Attributes, 6);
            Ensure(ref Practice, 4);
            Ensure(ref FactionSeals, 6);
            Ensure(ref Currency, GameLimits.CurrencyTypes);
            Ensure(ref Equipment, GameLimits.EquipmentSlots);
            Ensure(ref SkillBar, GameLimits.SkillSlots);
            for (int i = 0; i < SkillBar.Length; i++) SkillBar[i] ??= new GemLinkState();
            Ensure(ref FlaskCharges, GameLimits.Flasks);
        }

        public static CharacterState Create(string name, bool hardcore = false)
        {
            var hero = new CharacterState
            {
                Name = string.IsNullOrWhiteSpace(name) ? "Wayfarer" : name.Trim(),
                Hardcore = hardcore
            };
            VaultAbilityCatalog.ApplyDefaults(hero);
            return hero;
        }

    }

    [Serializable]
    public class StashTab
    {
        public List<ItemData> Items = new();
    }

    // Separate profile document shared across character slots.
    [Serializable]
    public class SharedStashData
    {
        public const int CurrentVersion = 2;
        public int Version = CurrentVersion;
        public StashTab[] Tabs = new StashTab[GameLimits.StashTabs];

        public SharedStashData()
        {
            for (int i = 0; i < Tabs.Length; ++i) Tabs[i] = new StashTab();
        }
    }

    public enum BindAction
    {
        Interact, Inventory, Abilities, Character, Workshop, Journal, Map, LootFilter,
        Potion, Tonic, Elixir, Dash, Ability1, Ability2, Ability3, Ability4
    }

    [Serializable]
    public class OptionsData
    {
        public float FieldOfView = 90, MouseSensitivity = 2;
        public float MasterVolume = 1, MusicVolume = .6f, EffectsVolume = 1;
        public bool HeadBob = true, InvertY, RelaxedVaultTimer;
        public int ScreenWidth = 1600, ScreenHeight = 900;
        public bool Fullscreen;
        public float TextScale = 1f;
        public int[] KeyBindings;

        public int EffectiveWidth => ScreenWidth <= 0 ? 1600 : ScreenWidth;
        public int EffectiveHeight => ScreenHeight <= 0 ? 900 : ScreenHeight;
        public float EffectiveTextScale => TextScale <= .1f ? 1f : Mathf.Clamp(TextScale, .9f, 1.25f);

        public static KeyCode DefaultKey(BindAction action) => action switch
        {
            BindAction.Interact => KeyCode.G,
            BindAction.Inventory => KeyCode.I,
            BindAction.Abilities => KeyCode.K,
            BindAction.Character => KeyCode.P,
            BindAction.Workshop => KeyCode.J,
            BindAction.Journal => KeyCode.B,
            BindAction.Map => KeyCode.Tab,
            BindAction.LootFilter => KeyCode.Z,
            BindAction.Potion => KeyCode.R,
            BindAction.Tonic => KeyCode.C,
            BindAction.Elixir => KeyCode.X,
            BindAction.Dash => KeyCode.V,
            BindAction.Ability1 => KeyCode.Mouse1,
            BindAction.Ability2 => KeyCode.Q,
            BindAction.Ability3 => KeyCode.E,
            BindAction.Ability4 => KeyCode.F,
            _ => KeyCode.None
        };

        public static string KeyLabel(KeyCode key) => key switch
        {
            KeyCode.Mouse0 => "LMB",
            KeyCode.Mouse1 => "RMB",
            KeyCode.Mouse2 => "MMB",
            KeyCode.Tab => "Tab",
            KeyCode.Space => "Space",
            KeyCode.LeftShift => "LShift",
            KeyCode.RightShift => "RShift",
            KeyCode.LeftControl => "LCtrl",
            KeyCode.RightControl => "RCtrl",
            KeyCode.LeftAlt => "LAlt",
            KeyCode.RightAlt => "RAlt",
            KeyCode.Return => "Enter",
            KeyCode.Backspace => "Bksp",
            KeyCode.Escape => "Esc",
            >= KeyCode.Alpha0 and <= KeyCode.Alpha9 => ((int)(key - KeyCode.Alpha0)).ToString(),
            >= KeyCode.Keypad0 and <= KeyCode.Keypad9 => "Num" + (int)(key - KeyCode.Keypad0),
            _ => key.ToString()
        };

        public KeyCode GetKey(BindAction action)
        {
            int index = (int)action;
            if (KeyBindings != null && (uint)index < KeyBindings.Length && KeyBindings[index] > 0)
                return (KeyCode)KeyBindings[index];
            return DefaultKey(action);
        }

        public string KeyLabel(BindAction action) => KeyLabel(GetKey(action));

        public bool IsBound(KeyCode key, BindAction except)
        {
            int count = Enum.GetValues(typeof(BindAction)).Length;
            for (int i = 0; i < count; i++)
            {
                var action = (BindAction)i;
                if (action != except && GetKey(action) == key) return true;
            }
            return false;
        }

        public void SetKey(BindAction action, KeyCode key)
        {
            if (key == KeyCode.None) return;
            int count = Enum.GetValues(typeof(BindAction)).Length;
            if (KeyBindings == null || KeyBindings.Length < count)
            {
                var next = new int[count];
                if (KeyBindings != null) Array.Copy(KeyBindings, next, KeyBindings.Length);
                for (int i = 0; i < count; i++)
                    if (next[i] <= 0) next[i] = (int)DefaultKey((BindAction)i);
                KeyBindings = next;
            }
            else
            {
                for (int i = 0; i < count; i++)
                    if (KeyBindings[i] <= 0) KeyBindings[i] = (int)DefaultKey((BindAction)i);
            }
            int index = (int)action;
            KeyCode previous = (KeyCode)KeyBindings[index];
            if (previous == key) return;
            for (int i = 0; i < KeyBindings.Length; i++)
            {
                if (i != index && (KeyCode)KeyBindings[i] == key)
                {
                    KeyBindings[i] = (int)previous;
                    break;
                }
            }
            KeyBindings[index] = (int)key;
        }

        public void ResetBindings()
        {
            int count = Enum.GetValues(typeof(BindAction)).Length;
            KeyBindings = new int[count];
            for (int i = 0; i < count; i++)
                KeyBindings[i] = (int)DefaultKey((BindAction)i);
        }
    }

    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 2;
        public int Version = CurrentVersion;
        public int SlotIndex;
        public int Seed;
        public long SavedUtcTicks;
        public CharacterState Character = new();
        public OptionsData Options = new();

        public static int NormalizeSeed(int raw)
        {
            int s = raw & int.MaxValue;
            return s == 0 ? 1 : s;
        }

        public static int ActiveDistrictSeed(int baseSeed, int districtRoll) =>
            NormalizeSeed(unchecked(NormalizeSeed(baseSeed) + districtRoll * 7919));
    }
}
