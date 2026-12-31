using System;
using System.Collections.Generic;

namespace Ashenfall.Core
{
    public static class GameLimits
    {
        public const int SaveSlots = 3, EquipmentSlots = 10, BagSize = 60, StashTabs = 3;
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
        public Class Class;
        public bool Hardcore;
        public bool IsDead;
        public int Level = 1;
        public long Experience;
        public int ParagonLevel;
        public int PassivePoints;
        public List<int> PassiveNodes = new();
        public List<KeystoneId> Keystones = new();
        public StatBlock BaseStats = StatBlock.Baseline;
        public float Life = 100, Mana = 50, Ward;
        public int Gold, Scrap, ArcaneDust, VeiledCrystals;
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

        public CharacterState()
        {
            for (int i = 0; i < SkillBar.Length; ++i) SkillBar[i] = new GemLinkState();
        }

        public bool HasPower(LegendaryPower power)
        {
            foreach (var item in Equipment)
                if (!ItemData.IsEmpty(item) && item.Powers.Contains(power)) return true;
            return false;
        }

        public static CharacterState Create(Class heroClass, string name, bool hardcore = false)
        {
            var hero = new CharacterState { Class = heroClass, Name = name, Hardcore = hardcore };
            switch (heroClass)
            {
                case Class.Vanguard:
                    hero.StartWith(SkillId.CleavingStrike, SkillId.ShieldBash, SkillId.LeapSlam, SupportGemId.GreaterArea);
                    break;
                case Class.Spellweaver:
                    hero.StartWith(SkillId.Fireball, SkillId.FrostNova, SkillId.ArcaneBlink, SupportGemId.MultipleProjectiles);
                    break;
                case Class.Shadowblade:
                    hero.StartWith(SkillId.PhantomArrow, SkillId.WhirlingBlades, SkillId.VenomTrap, SupportGemId.Pierce);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(heroClass));
            }
            return hero;
        }

        void StartWith(SkillId primary, SkillId secondary, SkillId third, SupportGemId support)
        {
            Skills.Add(primary);
            Skills.Add(secondary);
            Skills.Add(third);
            Supports.Add(support);
            for (int i = 0; i < Skills.Count; ++i)
                SkillBar[i] = new GemLinkState { HasSkill = true, Skill = Skills[i] };
            SkillBar[0].TryLink(support);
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
        public StashTab[] Tabs = new StashTab[GameLimits.StashTabs];

        public SharedStashData()
        {
            for (int i = 0; i < Tabs.Length; ++i) Tabs[i] = new StashTab();
        }
    }

    [Serializable]
    public class OptionsData
    {
        public float FieldOfView = 90, MouseSensitivity = 2;
        public float MasterVolume = 1, MusicVolume = .6f, EffectsVolume = 1;
        public bool HeadBob = true, InvertY, RelaxedVaultTimer;
    }

    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 1;
        public int Version = CurrentVersion;
        public int SlotIndex;
        public int Seed;
        public long SavedUtcTicks;
        public CharacterState Character = new();
        public OptionsData Options = new();
    }
}
