using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.Presentation;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using static Ashenfall.Core.VaultInteractionKind;
using static Ashenfall.Core.VaultObjectiveKind;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class VaultObjectiveTests : VaultFixture
    {
        void Extract()
        {
            Assert.True(Run.ObjectiveComplete);
            Assert.AreEqual(Run.ObjectiveGoal, Run.ObjectiveProgress);
            Assert.IsNull(Run.Summary);
            Use(Prop(ExtractionPortal));
            Assert.AreEqual(PanelId.VaultSummary, Game.UI.Panel);
            Assert.True(Run.Summary.Extracted);
            Assert.True(Run.Summary.CrateEarned);
            Assert.AreEqual(Map.Objective, Run.Summary.Objective);
        }

        [Test]
        public void DefendingEachBrazierRequiresTheLastKillOfTheSecondWave()
        {
            Enter(Braziers);
            Assert.AreEqual(3, Run.ObjectiveGoal);
            for (int i = 0; i < 3; ++i)
            {
                var brazier = Prop(Brazier);
                Use(brazier);
                Assert.False(brazier.Available);
                Assert.False(Game.Monsters.Monsters.Single(m => m.IsBoss).Rushing);
                for (int wave = 0; wave < 2; wave++)
                {
                    var defenders = Defenders();
                    Assert.AreEqual(3, defenders.Length);
                    Assert.AreEqual(1, defenders.Count(m => m.Crown));
                    foreach (var enemy in defenders)
                    {
                        Assert.AreEqual(i, Run.ObjectiveProgress);
                        Assert.False(Run.ObjectiveComplete);
                        Assert.True(enemy.Rushing);
                        Assert.AreEqual(brazier.transform.position.y, enemy.transform.position.y, .1);
                        Defeat(enemy);
                    }
                }
                Assert.IsEmpty(Defenders());
                Assert.AreEqual(i + 1, Run.ObjectiveProgress);
            }
            Extract();
            Assert.AreEqual(18, Run.Summary.Kills);
            Assert.AreEqual(6, Run.Summary.Champions);
        }

        [Test]
        public void JackpotQuadruplesElixirButOnlyTouchingRevealedLodestoneCompletesRun()
        {
            int seed = Enumerable.Range(0, 100).First(i =>
                DungeonGenerator3D.GenerateVault(i).ElixirJackpot == VaultProgressKind.Chests);
            Enter(ElixirRush, seed);
            int effects = 0;
            Game.Events.Subscribe<VaultEffectEvent>(e => { if (e.Cue == Cue.Lodestone) ++effects; });
            var stone = Game.World.Objects.Single(o => o.VaultKind == Lodestone);
            Assert.False(stone.Available);
            Assert.AreEqual(100, Run.ObjectiveGoal);
            Use(Prop(CoinPile));
            Assert.AreEqual(8, Run.ObjectiveProgress);
            for (int i = 1; i <= 4; ++i)
            {
                Assert.False(Game.World.LodestoneEnabled);
                Use(Prop(Chest));
                Assert.AreEqual(Mathf.Min(100, 8 + i * 24), Run.ObjectiveProgress);
            }
            Assert.True(Game.World.LodestoneEnabled);
            Assert.False(Run.ObjectiveComplete);
            Assert.AreEqual(1, effects);
            Game.Rig.Motor.Teleport(stone.transform.position + Vector3.up * 2);
            Game.World.TickVault(.01f);
            Assert.IsNull(Run.Summary);
            Game.Rig.Motor.Teleport(stone.transform.position);
            Game.World.TickVault(.01f);
            Assert.True(Run.ObjectiveComplete);
            Assert.False(stone.Available);
            Assert.True(Run.Summary.CrateEarned);
            Assert.True(Run.Summary.Extracted);
            Assert.AreEqual(PanelId.VaultSummary, Game.UI.Panel);
        }

        [Test]
        public void ScavengerChecklistCapsEachRelicAndNeedsExplicitTurnIn()
        {
            Enter(ScavengerHunt);
            var altar = Prop(ScavengerAltar);
            Use(altar);
            Assert.False(Run.ObjectiveComplete);
            Assert.Zero(Run.ObjectiveProgress);
            Assert.AreEqual(Map.ScavengerNeeds.Sum(), Run.ObjectiveGoal);
            void Gather(VaultChestKind kind, ScavengerItemId id)
            {
                int index = (int)id;
                for (int i = 1; i <= Map.ScavengerNeeds[index]; ++i)
                {
                    Use(Cache(kind));
                    Assert.AreEqual(i, Run.ScavengerCounts[index]);
                }
            }
            Gather(VaultChestKind.Ornate, ScavengerItemId.CrimsonGoblet);
            int subtotal = Run.ObjectiveProgress;
            Use(Cache(VaultChestKind.Wooden));
            Assert.AreEqual(subtotal, Run.ObjectiveProgress);
            Gather(VaultChestKind.Gilded, ScavengerItemId.GildedIdol);
            Gather(VaultChestKind.Living, ScavengerItemId.LivingSpore);
            Use(altar);
            Assert.False(Run.ObjectiveComplete);
            for (int i = 0; i < Map.ScavengerNeeds[(int)ScavengerItemId.ChampionCrest]; ++i)
            {
                Use(Prop(VaultOre));
            }
            CollectionAssert.AreEqual(Map.ScavengerNeeds, Run.ScavengerCounts);
            Assert.AreEqual(Run.ObjectiveGoal, Run.ObjectiveProgress);
            Assert.False(Run.ObjectiveComplete);
            Use(altar);
            Assert.IsNull(Run.Summary);
            Extract();
        }

        [Test]
        public void NonHuntBossCannotUnlockHoardOrAdvanceObjective()
        {
            Enter(ElixirRush);
            var hoard = Game.World.Objects.Where(o => o.VaultKind == Chest && Map.Chests[o.VaultIndex].GuardianLocked).ToArray();
            Assert.AreEqual(3, hoard.Length);
            Defeat(Game.Monsters.Monsters.Single(m => m.IsBoss));
            Assert.True(hoard.All(o => !o.Available));
            Assert.Zero(Run.ObjectiveProgress);
            Assert.Zero(Hero.Experience);
            Assert.IsEmpty(Game.World.Loot);
        }

        [Test]
        public void VaultGuardianDoesNotAwardCampaignVictoryOrWaystones()
        {
            Enter(GuardianHunt);
            var boss = Game.Monsters.Monsters.Single(m => m.IsBoss);
            var hoard = Game.World.Objects.Where(o => o.VaultKind == Chest && Map.Chests[o.VaultIndex].GuardianLocked).ToArray();
            Assert.AreEqual(3, hoard.Length);
            Assert.True(hoard.All(o => !o.Available));
            Assert.AreEqual(BossId.AstralRiftGuardian, boss.Data.Boss);
            Assert.AreEqual(Map.BossSpawn, boss.transform.position);
            Assert.GreaterOrEqual(Map.Updrafts.Count(p => Map.Rooms[p.RoomIndex].Tier == VaultRoomTier.Boss), 2);
            Game.Actions.Vault.HunterPulse();
            Assert.True(Run.Beacons.Any(b => b.Kind == Guardian));
            Defeat(boss);
            Assert.AreEqual(GameState.Rift, Game.State);
            Assert.IsEmpty(Hero.DefeatedBosses);
            Assert.IsEmpty(Hero.Waystones);
            Assert.False(Hero.Waypoints.Contains(ActId.AstralRift));
            Assert.IsEmpty(Game.World.Loot);
            Assert.Zero(Hero.Experience);
            Assert.True(hoard.All(o => o.Available));
            foreach (var chest in hoard) Use(chest);
            Assert.AreEqual(3, Game.World.Loot.Count(l => l.Item.Rarity >= Rarity.Legendary));
            Game.Actions.Vault.CycleHunterFilter();
            Assert.False(Run.Beacons.Any(b => b.Kind == Guardian));
            Extract();
            Assert.True(Game.ClaimCrate());
            Assert.True(Game.ContinueSummary());
            Assert.False(Game.Travel(ActId.SunkenCatacombs));
            Assert.False(Map.IsVault);
            Assert.IsNull(Run.Summary);
            Assert.False(Game.Rig.HunterEnabled);
        }

        [TestCase(0, CompletionCrateTier.Standard, Rarity.Rare)]
        [TestCase(1, CompletionCrateTier.Gilded, Rarity.Legendary)]
        [TestCase(2, CompletionCrateTier.Omega, Rarity.Mythic)]
        public void SeededBingoLinesAwardExactlyOneCrateWithMatchingQualityAndCurrency(
            int lines, CompletionCrateTier tier, Rarity rarity)
        {
            Enter(seed: 5229);
            var changes = new List<int>();
            int completions = 0, cues = 0;
            Game.Events.Subscribe<BingoUpdatedEvent>(e => changes.Add(e.Card.CompletedLines));
            Game.Events.Subscribe<VaultCompletedEvent>(e => { Assert.AreSame(Run.Summary, e.Summary); ++completions; });
            Game.Events.Subscribe<VaultEffectEvent>(e => { if (e.Cue == Cue.Crate) ++cues; });
            // Seed 5229 has Ornate, objective, skull gate across the last row
            // and Ornate, Challenge, Omega along the other diagonal.
            if (lines > 0)
            {
                Use(Prop(DungeonDoor));
                Use(Cache(VaultChestKind.Ornate));
                Use(Cache(VaultChestKind.Ornate));
            }
            Assert.Zero(Run.Bingo.CompletedLines);
            IgniteMonoliths();
            Assert.AreEqual(Mathf.Min(1, lines), Run.Bingo.CompletedLines);
            if (lines == 2)
            {
                foreach (var room in new[] { VaultRoomTier.Challenge, VaultRoomTier.Omega })
                {
                    Game.Rig.Motor.Teleport(Map.Rooms.First(r => r.Tier == room).Center);
                    Game.TickVault(.1f);
                }
            }
            Assert.AreEqual(lines, changes.Last());
            Extract();
            Assert.AreEqual(lines, Run.Summary.BingoLines);
            Assert.AreEqual(tier, Run.Summary.CrateTier);
            Assert.AreEqual(1, completions);
            Assert.False(Game.ContinueSummary());
            Assert.False(Game.ReturnToTitle());
            Assert.False(Game.Travel(ActId.Sanctuary));
            Game.ShowPanel(PanelId.None);
            Assert.AreEqual(PanelId.VaultSummary, Game.UI.Panel);
            int gold = Hero.Gold, orbs = Hero.Currency[(int)CurrencyOrbId.Exalted], count = Hero.Inventory.Count;
            Game.Actions.Vault.ClaimCrate();
            Assert.True(Run.Summary.CrateClaimed);
            Assert.False(Game.ClaimCrate());
            Assert.AreEqual(1, cues);
            Assert.AreEqual(count + 1, Hero.Inventory.Count);
            Assert.AreEqual(rarity, Hero.Inventory.Last().Rarity);
            Assert.AreEqual(gold + (lines + 1) * 100, Hero.Gold);
            Assert.AreEqual(orbs + lines + 1, Hero.Currency[(int)CurrencyOrbId.Exalted]);
            Assert.True(Game.ContinueSummary());
            Assert.AreEqual(GameState.Sanctuary, Game.State);
            Assert.IsNull(Run.Bingo);
            Assert.IsNull(Hero.PendingVaultSummary);
        }
    }
}
