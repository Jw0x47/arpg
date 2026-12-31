namespace Ashenfall.Core
{
    // Persisted IDs are append-only. Zero-based IDs also index equipment, currency and flask arrays.
    public enum Class { Vanguard, Spellweaver, Shadowblade }
    public enum Slot { MainHand, OffHand, Helm, Chest, Gloves, Boots, Belt, Amulet, RingLeft, RingRight }
    public enum Rarity { Common, Magic, Rare, Legendary, Set, Mythic }
    public enum WeaponType { None, Greatsword, Axe, Warhammer, Dagger, Bow, Staff, Wand, HeaterShield, TowerShield }
    public enum Element { Physical, Fire, Cold, Lightning, Chaos }
    public enum Ailment { Ignite, Chill, Freeze, Shock, Poison, Bleed }
    public enum SkillId
    {
        CleavingStrike, SeismicSlam, WhirlwindCyclone, ShieldBash, LaceratingThrust,
        PhantomArrow, RainOfArrows, SpectralThrow, VenomTrap,
        Fireball, ChainLightning, GlacialSpike, FrostNova, IncinerateBeam, RaiseBoneSentinel,
        LeapSlam, ArcaneBlink, WhirlingBlades
    }
    public enum SkillSlot { LMB, RMB, Q, E, R, F }
    public enum SupportGemId
    {
        MultipleProjectiles, Chain, Pierce, Fork, GreaterArea, ConcentratedForce,
        FasterAttacksCasting, SpellEchoMultistrike, LifeLeech, AddedFireDamage, AddedColdDamage,
        AddedLightningDamage
    }
    public enum FlaskId { Crimson, Azure, Quicksilver, Granite, Quartz }
    public enum CurrencyOrbId { Transmutation, Alteration, Regal, Chaos, Exalted, SocketChisel, Essence }
    public enum EssenceType { Ember, Rime, Storm }
    public enum KeystoneId { BloodPact, IronBulwark, ElementalEquilibrium, GlassSovereign, ArcaneCapacitor, TempestStep }
    public enum ShrineType { Frenzy, ConduitLightning, Invulnerability, Fortune, Haste }
    public enum MonsterArchetype
    {
        Swarmer, Archer, Summoner, Hound, ShieldKnight, Wisp, Bomber, Golem, BeamCultist,
        Gargoyle, Revenant, Brute, TreasureGoblin
    }
    public enum MonsterRank { Normal, Champion, Rare, Boss }
    public enum EliteAffix { Molten, ArcaneLaserBeam, FrozenPulse, Vampiric, Mortar, Teleporter, Shielding, Hasted, Avenger }
    public enum BossId { Malakor, Vaelith, Ignaroth, AstralRiftGuardian }
    public enum ActId { Sanctuary, SunkenCatacombs, FrostspireBastion, CinderforgeCaldera, AstralRift }
    public enum GameState { Title, Loading, Sanctuary, Dungeon, Rift, Paused, Dead, Victory }
    public enum LootFilterLevel { All, MagicPlus, RarePlus, LegendaryPlus }
    public enum PanelId
    {
        None, Inventory, Gems, Passives, Quests, Crafting, Gambling, Vendor, Stash, MapDevice,
        Waypoint, Pause, Options, Controls, Bingo, BountyTable, VaultSummary
    }
    public enum LegendaryPower
    {
        MagmaWaveOnSlam, ChainLightningOnCrit, FrostNovaOnParry, FireTrailOnDash,
        CorpseExplosionOnKill, ManaShield, ExtraBoneSentinel, SplitArrowsOnCrit,
        IgniteOnHit, PoisonOnCrit, BleedOnMelee, ShockOnBlock, FreezeOnCrit, LeechOnKill,
        WardOnHit, ManaOnKill, ExtraProjectile, ExtraChain, AreaOnSlam, EchoOnCast,
        PhasingOnDash, FlaskOnCrit, Thorns, MaxResistances
    }

    public static class WeaponTypeExtensions
    {
        public static bool IsTwoHanded(this WeaponType weapon) =>
            weapon is WeaponType.Greatsword or WeaponType.Warhammer or WeaponType.Staff or WeaponType.Bow;
    }
}
