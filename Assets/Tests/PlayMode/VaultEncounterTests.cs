using System.Collections.Generic;
using System.Linq;
using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Progression;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using static Ashenfall.Core.VaultInteractionKind;

namespace Ashenfall.Tests.PlayMode
{
    public abstract class VaultFixture : MainSceneFixture
    {
        protected VaultUiData Run => Game.Data.Vault;
        protected DungeonLayoutData Map => Game.Layout;
        protected int Essence => Hero.Currency[(int)CurrencyOrbId.Essence];

        protected void Enter(VaultObjectiveKind objective = VaultObjectiveKind.Monoliths, int seed = 0)
        {
            StartHero(seed: seed);
            Assert.True(Game.OpenVault(seed, objective));
            Assert.True(Map.IsVault);
            Assert.AreEqual(objective, Map.Objective);
            Assert.AreEqual(GameState.Rift, Game.State);
            Assert.False(Run.ObjectiveComplete);
            Assert.Positive(Run.ObjectiveGoal);
        }

        protected WorldObject Prop(VaultInteractionKind kind) =>
            Game.World.Objects.First(o => o.VaultKind == kind && o.Available);

        protected WorldObject Cache(VaultChestKind kind) => Game.World.Objects.First(o => o.VaultKind == Chest &&
            o.Available && Map.Chests[o.VaultIndex].Kind == kind);

        protected void Defeat(MonsterActor actor)
        {
            Assert.True(actor.IsAlive);
            var result = actor.TakeDamage(new CombatHitInfo {
                Faction = Faction.Player, Damage = actor.MaxLife,
                Flags = HitFlags.DamageOverTime, Source = Game.Rig.gameObject });
            Assert.True(result.Killed);
            Assert.False(actor.IsAlive);
        }

        protected MonsterActor[] Defenders() => Game.Monsters.Monsters.Where(m => m.IsAlive && !m.IsBoss && !Map.Spawns.Contains(m.Data)).ToArray();

        protected void IgniteMonoliths()
        {
            int lit = 0;
            foreach (var obj in Game.World.Objects.Where(o => o.VaultKind == Monolith).ToArray())
            {
                Assert.False(Run.ObjectiveComplete);
                Use(obj);
                Assert.False(obj.Available);
                obj.Interact(Game.Rig.gameObject);
                Assert.AreEqual(++lit, Run.ObjectiveProgress);
            }
            Assert.That(lit, Is.InRange(3, 5));
            Assert.True(Run.ObjectiveComplete);
        }

        protected void Reload()
        {
            Assert.True(Game.ReturnToTitle());
            Assert.True(Game.Continue(0));
        }
    }

    public sealed class VaultEncounterTests : VaultFixture
    {
        WorldTarget Cage(int index) => Game.World.Targets.Single(t => t.Kind == TargetKind.Spawner && t.SpawnerIndex == index);

        [Test]
        public void CageActivatesAtTwelveMetresInThreeDimensionsAndExhaustsWithoutBonus()
        {
            Enter();
            int index = Map.Spawners.FindIndex(s => s.Champion && s.DungeonDoorIndex < 0);
            var data = Map.Spawners[index];
            var target = Cage(index);
            var events = new List<SpawnerEvent>();
            Game.Events.Subscribe<SpawnerEvent>(e => { if (e.SpawnerIndex == index) events.Add(e); });
            Assert.AreEqual(Map.Spawns.Count, Game.Monsters.Monsters.Count);
            Assert.AreEqual(1, Game.Monsters.Monsters.Count(m => m.IsBoss));
            int before = Essence;
            Game.Rig.Motor.Teleport(data.Position + Vector3.up * 12.01f);
            Game.World.TickVault(.1f);
            Assert.IsEmpty(events);
            Game.Rig.Motor.Teleport(data.Position + Vector3.up * 12);
            Game.ShowPanel(PanelId.Bingo);
            Game.World.TickVault(5);
            Assert.IsEmpty(events);
            Game.ShowPanel(PanelId.None);
            int existing = Defenders().Length;
            Game.World.TickVault(.01f);
            CollectionAssert.AreEqual(new[] { SpawnerEventKind.Activated, SpawnerEventKind.Wave }, events.Select(e => e.Kind));
            var wave = Defenders().Skip(existing).ToArray();
            Assert.AreEqual(data.WaveSize, wave.Length);
            var champion = wave.Single(m => m.Data.Rank == MonsterRank.Champion);
            Assert.IsNotEmpty(champion.Affixes);
            Assert.True(champion.Crown.gameObject.activeInHierarchy);
            Assert.True(champion.Engaged);
            for (int i = 1; i <= data.WaveBudget + 1; ++i) Game.World.TickVault(2.41f);
            Assert.False(target.IsAlive);
            Assert.AreEqual(data.WaveBudget, events.Count(e => e.Kind == SpawnerEventKind.Wave));
            Assert.AreEqual(1, events.Count(e => e.Kind == SpawnerEventKind.Fizzled));
            Assert.Zero(events.Last().WavesRemaining);
            Assert.False(target.TakeDamage(new CombatHitInfo { Damage = 200 }).Killed);
            Assert.False(events.Any(e => e.Kind == SpawnerEventKind.Shattered));
            Assert.AreEqual(before, Essence);
            Defeat(champion);
            Assert.False(champion.Crown.gameObject.activeSelf);
        }

        [Test]
        public void StarterCleaveShattersCageOnceAndCancelsPendingWaves()
        {
            Enter();
            var cage = Cage(0);
            var events = new List<SpawnerEventKind>();
            Game.Events.Subscribe<SpawnerEvent>(e => { if (e.SpawnerIndex == 0) events.Add(e.Kind); });
            var aim = cage.transform.position + Vector3.up;
            Game.Rig.Motor.Teleport(cage.transform.position + Vector3.back * 2.5f);
            Game.World.TickVault(.1f);
            int before = Essence;
            for (int i = 0; i < 8 && cage.IsAlive; ++i)
            {
                Cast(aim);
                Game.Combat.Tick(.6f);
            }
            Assert.False(cage.IsAlive);
            Assert.False(cage.TakeDamage(new CombatHitInfo { Damage = 100 }).Killed);
            for (int i = 0; i < 4; ++i) Game.World.TickVault(5);
            CollectionAssert.AreEqual(new[] { SpawnerEventKind.Activated, SpawnerEventKind.Wave, SpawnerEventKind.Shattered }, events);
            Assert.AreEqual(before + 1, Essence);
            Use(Prop(ExtractionPortal));
            Assert.AreEqual(1, Run.Summary.SpawnersShattered);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void SkullGateUnlocksOnlyItsOwnChampionChamber(int index)
        {
            Enter();
            var locked = Game.World.Objects.Where(o => o.VaultKind == Chest &&
                Map.Chests[o.VaultIndex].DungeonDoorIndex == index).ToArray();
            Assert.That(locked.Length, Is.InRange(3, 5));
            var cage = Cage(Map.Spawners.FindIndex(s => s.DungeonDoorIndex == index));
            Assert.False(cage.IsAlive);
            Assert.True(locked.All(o => !o.Available));
            var door = Game.World.Objects.Single(o => o.VaultKind == DungeonDoor && o.VaultIndex == index);
            var chamber = Map.DungeonDoors[index].ChamberCenter;
            Game.Rig.Motor.Teleport(chamber);
            Game.World.TickVault(.1f);
            Assert.IsEmpty(Defenders());
            Use(door);
            Assert.False(door.Available);
            Assert.True(locked.All(o => o.Available));
            Assert.True(cage.IsAlive);
            Assert.False(Cage(Map.Spawners.FindIndex(s => s.DungeonDoorIndex == 1 - index)).IsAlive);
            Game.Rig.Motor.Teleport(chamber);
            Game.World.TickVault(.1f);
            Assert.True(Defenders().Any(m => m.Crown && Vector3.Distance(m.transform.position, chamber) < 3));
            var reward = locked.Single(o => Map.Chests[o.VaultIndex].Kind == VaultChestKind.Altar);
            int count = Game.World.Loot.Count;
            Use(reward);
            Assert.AreEqual(count + 1, Game.World.Loot.Count);
            Assert.That(Game.World.Loot.Last().Item.Rarity, Is.InRange(Rarity.Legendary, Rarity.Mythic));
        }

        [TestCase(PatronId.Ember, 25)]
        [TestCase(PatronId.Rime, 100)]
        [TestCase(PatronId.Storm, 20)]
        [TestCase(PatronId.Void, 5)]
        public void OnlyTrialDefendersUnlockTheAltarAndTemporaryBlessing(PatronId patron, int buff)
        {
            Enter();
            float Stat() => patron switch {
                PatronId.Ember => Game.Combat.Stats.DamagePercent,
                PatronId.Rime => Game.Combat.Stats.Armor,
                PatronId.Storm => Game.Combat.Stats.MoveSpeedPercent,
                _ => Game.Combat.Stats.LifeLeech
            };
            float baseStat = Stat();
            int index = Map.Altars.FindIndex(a => a.Patron == patron);
            var prize = Game.World.Objects.Single(o => o.VaultKind == Chest && Map.Chests[o.VaultIndex].AltarIndex == index);
            Assert.False(prize.Available);
            Use(Game.World.Objects.Single(o => o.VaultKind == PatronAltar && o.VaultIndex == index));
            var defenders = Defenders();
            Assert.AreEqual(Map.Altars[index].RequiredKills, defenders.Length);
            Defeat(Game.Monsters.Spawn(new MonsterSpawnData { Position = Map.PlayerSpawn }));
            foreach (var actor in defenders)
            {
                Assert.False(prize.Available);
                Assert.AreEqual(baseStat, Stat());
                Defeat(actor);
            }
            Assert.True(prize.Available);
            Assert.AreEqual(baseStat + buff, Stat());
            Use(prize);
            Assert.That(Game.World.Loot.Last().Item.Rarity, Is.InRange(Rarity.Legendary, Rarity.Mythic));
            Use(Prop(ExtractionPortal));
            Assert.True(Game.ContinueSummary());
            Assert.AreEqual(baseStat, Stat());
        }

        [Test]
        public void TargetedCachesAwardDistinctGearCurrencyAndProgressOnlyOnce()
        {
            Enter(VaultObjectiveKind.ScavengerHunt);
            var grants = new List<VaultLootEvent>();
            Game.Events.Subscribe<VaultLootEvent>(grants.Add);
            void Open(VaultChestKind kind)
            {
                var chest = Cache(kind);
                int count = grants.Count;
                Use(chest);
                Assert.False(chest.Available);
                chest.Interact(Game.Rig.gameObject);
                Assert.AreEqual(count + 1, grants.Count);
                Assert.AreEqual(kind, grants.Last().ChestKind);
            }
            int level = Game.Monsters.Level, gold = Hero.Gold;
            Open(VaultChestKind.Wooden);
            Assert.That(Hero.Gold - gold, Is.InRange(15 + level, 25 + level));
            Assert.AreEqual(level, Game.World.Loot.Single().Item.Level);
            int orbs = Hero.Currency.Sum();
            int Valuable() => Hero.Currency[(int)CurrencyOrbId.Chaos] + Hero.Currency[(int)CurrencyOrbId.Exalted] +
                Hero.Currency[(int)CurrencyOrbId.SocketChisel];
            int rareOrbs = Valuable();
            Open(VaultChestKind.Ornate);
            Assert.AreEqual(2, Game.World.Loot.Count);
            Assert.That(Game.World.Loot.Last().Item.Rarity, Is.InRange(Rarity.Rare, Rarity.Legendary));
            Assert.AreEqual(orbs + 1, Hero.Currency.Sum());
            Assert.AreEqual(rareOrbs + 1, Valuable());
            gold = Hero.Gold;
            Open(VaultChestKind.Gilded);
            Assert.AreEqual(5, Hero.ArcaneDust);
            Assert.AreEqual(2, Hero.VeiledCrystals);
            Assert.AreEqual(orbs + 4, Hero.Currency.Sum());
            Assert.That(Hero.Gold - gold, Is.InRange(50 + 3 * level, 90 + 3 * level));
            int essence = Essence;
            Hero.FlaskCharges[0] = 1;
            Open(VaultChestKind.Living);
            Assert.AreEqual(2, Hero.FlaskCharges[0]);
            Assert.AreEqual(essence + 1, Essence);
            Assert.AreEqual(2, Game.World.Loot.Count);
            gold = Hero.Gold;
            Use(Prop(CoinPile));
            Assert.That(Hero.Gold - gold, Is.InRange(35 + 2 * level, 65 + 2 * level));
            int chisel = Hero.Currency[(int)CurrencyOrbId.SocketChisel];
            Use(Prop(VaultOre));
            Assert.AreEqual(6, Hero.Scrap);
            Assert.AreEqual(4, Hero.VeiledCrystals);
            Assert.AreEqual(chisel + 1, Hero.Currency[(int)CurrencyOrbId.SocketChisel]);
            Assert.AreEqual(6, grants.Count);
            Use(Prop(ExtractionPortal));
            Assert.AreEqual(4, Run.Summary.ChestsOpened);
            Assert.AreEqual(Hero.Gold - 100, Run.Summary.Gold);
            int xp = 25 + 55 + 60 + 95 + 45 + 25 * level + Hero.Gold - gold;
            Assert.AreEqual(xp, Run.Summary.Experience);
            Assert.AreEqual(xp / 2, Run.Summary.ExtractionBonusXp);
            Assert.Zero(Run.Summary.Kills);
            Assert.AreEqual(xp + xp / 2, Hero.Experience + Enumerable.Range(1, Hero.Level - 1).Sum(ProgressionService.RequiredXP));
        }
    }
}
