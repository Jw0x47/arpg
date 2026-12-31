using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Ashenfall.Core.VaultInteractionKind;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class VaultSessionTests : VaultFixture
    {
        [TestCase(Class.Vanguard, PanelId.Quests)]
        [TestCase(Class.Spellweaver, PanelId.MapDevice)]
        [TestCase(Class.Shadowblade, PanelId.BountyTable)]
        public void NewHeroCanEnterWithoutCampaignUnlockAndResumeAtHome(Class heroClass, PanelId panel)
        {
            StartHero(heroClass, seed: 414);
            Assert.IsEmpty(Hero.Waystones);
            Game.ShowPanel(PanelId.Bingo);
            Assert.AreEqual(PanelId.None, Game.UI.Panel);
            Assert.False(Game.Rig.TryHunterPulse());
            if (panel == PanelId.Quests) Game.ShowPanel(panel);
            else Use(panel == PanelId.MapDevice ? WorldObjectKind.MapDevice : WorldObjectKind.BountyTable);
            Assert.AreEqual(panel, Game.UI.Panel);
            Game.Actions.OpenVault();
            Assert.True(Map.IsVault);
            Assert.AreEqual(414, Map.Seed);
            Assert.AreEqual(1, Game.Monsters.Level);
            Assert.AreEqual(1, Hero.VaultRoll);
            Assert.AreEqual(100, Hero.Gold);
            Assert.False(Game.Travel(ActId.Sanctuary));
            Assert.False(Game.OpenVault());
            Game.Actions.Vault.CycleHunterFilter();
            Reload();
            Assert.AreEqual(GameState.Sanctuary, Game.State);
            Assert.IsNull(Run.Summary);
            Assert.False(Game.ClaimCrate());
            Assert.AreEqual(HunterFilter.Objectives, Hero.HunterFilter);
            Assert.True(Game.OpenVault());
            Assert.AreEqual(414 + 7919, Map.Seed);
            Assert.AreEqual(2, Hero.VaultRoll);
        }

        [Test]
        public void ClockPausesInBingoHonorsRelaxedModeAndExpiresExactlyOnceAfterHourglass()
        {
            Enter();
            int finished = 0;
            Game.Events.Subscribe<VaultCompletedEvent>(e => ++finished);
            Assert.AreEqual(15 * 60, Run.RemainingSeconds);
            Game.TickVault(30);
            Game.ShowPanel(PanelId.Bingo);
            Assert.AreEqual(PanelId.Bingo, Game.UI.Panel);
            Game.TickVault(1800);
            Assert.AreEqual(870, Run.RemainingSeconds);
            Assert.True(Game.World.Paused && Game.Monsters.Paused && Game.Combat.Paused);
            Game.ShowPanel(PanelId.Options);
            Game.Actions.ApplyOptions(new OptionsData { RelaxedVaultTimer = true });
            Game.ShowPanel(PanelId.None);
            Game.TickVault(1000);
            Assert.AreEqual(870, Run.RemainingSeconds);
            var hourglass = Prop(Hourglass);
            Hero.FlaskCharges[0] = 1;
            Use(hourglass);
            hourglass.Interact(Game.Rig.gameObject);
            Assert.AreEqual(2, Hero.FlaskCharges[0]);
            Assert.AreEqual(960, Run.RemainingSeconds);
            Game.Actions.ApplyOptions(new OptionsData { RelaxedVaultTimer = false });
            IgniteMonoliths();
            Use(Cache(VaultChestKind.Wooden));
            Game.TickVault(959.5f);
            Assert.IsNull(Run.Summary);
            Assert.AreEqual(.5f, Run.RemainingSeconds);
            Game.TickVault(3);
            Game.TickVault(1000);
            Assert.Zero(Run.RemainingSeconds);
            Assert.AreEqual(1990, Run.Summary.ElapsedSeconds);
            Assert.AreEqual(1, finished);
            Assert.True(Run.Summary.TimedOut);
            Assert.True(Run.Summary.ObjectiveComplete);
            Assert.False(Run.Summary.Extracted);
            Assert.Positive(Run.Summary.Experience);
            Assert.Zero(Run.Summary.ExtractionBonusXp);
            Assert.False(Run.Summary.CrateEarned);
            Assert.False(Game.ClaimCrate());
            Assert.True(Game.ContinueSummary());
            Assert.AreEqual(GameState.Sanctuary, Game.State);
        }

        [Test]
        public void EarlyPortalExitGrantsNoCrateEvenWithABingoLine()
        {
            Enter(seed: 5229);
            Use(Cache(VaultChestKind.Ornate));
            Use(Cache(VaultChestKind.Ornate));
            foreach (var tier in new[] { VaultRoomTier.Challenge, VaultRoomTier.Omega })
            {
                Game.Rig.Motor.Teleport(Map.Rooms.First(r => r.Tier == tier).Center);
                Game.TickVault(.1f);
            }
            Assert.AreEqual(1, Run.Bingo.CompletedLines);
            Use(Prop(ExtractionPortal));
            Assert.True(Run.Summary.Extracted);
            Assert.False(Run.Summary.TimedOut);
            Assert.False(Run.Summary.ObjectiveComplete);
            Assert.False(Run.Summary.CrateEarned);
            Assert.False(Game.ClaimCrate());
            Assert.True(Game.ContinueSummary());
            Assert.IsNull(Hero.PendingVaultSummary);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeathBeforeExtractionVoidsRewardAndRespectsHardcore(bool hardcore)
        {
            StartHero(Class.Vanguard, hardcore);
            Assert.True(Game.OpenVault(0, VaultObjectiveKind.Monoliths));
            IgniteMonoliths();
            Use(Cache(VaultChestKind.Wooden));
            Assert.True(Damage(100000).Killed);
            Assert.AreEqual(PanelId.VaultSummary, Game.UI.Panel);
            Assert.False(Run.Summary.Extracted);
            Assert.Positive(Run.Summary.Experience);
            Assert.Zero(Run.Summary.ExtractionBonusXp);
            Assert.False(Run.Summary.TimedOut);
            Assert.False(Run.Summary.CrateEarned);
            Assert.False(Game.ClaimCrate());
            Assert.True(Game.ContinueSummary());
            Assert.AreEqual(GameState.Dead, Game.State);
            Assert.AreEqual(!hardcore, Game.Respawn());
            if (!hardcore) Assert.AreEqual(GameState.Sanctuary, Game.State);
            Assert.True(Game.ReturnToTitle());
            Assert.AreEqual(hardcore, Game.Data.Saves[0].Character.IsDead);
            Assert.AreEqual(!hardcore, Game.Continue(0));
        }

        [UnityTest]
        public IEnumerator HunterPulseFiltersThroughFloorsAndExpiresInGameplayTime()
        {
            Enter();
            var pulses = new List<HunterPulseEvent>();
            Game.Events.Subscribe<HunterPulseEvent>(pulses.Add);
            Game.ShowPanel(PanelId.Pause);
            Game.Actions.Vault.HunterPulse();
            Game.Actions.Vault.CycleHunterFilter();
            Assert.IsEmpty(pulses);
            Assert.AreEqual(HunterFilter.All, Hero.HunterFilter);
            Game.ShowPanel(PanelId.None);
            Game.Actions.Vault.HunterPulse();
            Assert.AreEqual(10, pulses.Single().Duration);
            Assert.AreEqual(Game.Rig.transform.position, pulses.Single().Origin);
            Assert.AreEqual(10, Run.HunterSeconds);
            Assert.True(Run.Beacons.Any(b => b.Position.y < Eye.position.y - 2));
            Assert.True(Run.Beacons.Any(b => b.Position.y > Eye.position.y + 10));
            Assert.True(Run.Beacons.Any(b => b.Kind == DungeonDoor && Vector3.Distance(Eye.position, b.Position) > 50));
            int initial = Run.Beacons.Count;
            var opened = Cache(VaultChestKind.Ornate);
            Use(opened);
            foreach (var filter in new[] { HunterFilter.Objectives, HunterFilter.Ornate, HunterFilter.Gilded,
                HunterFilter.Living, HunterFilter.Spawners, HunterFilter.All })
            {
                Game.Actions.Vault.CycleHunterFilter();
                Assert.AreEqual(filter, Hero.HunterFilter);
                Assert.IsNotEmpty(Run.Beacons);
                switch (filter)
                {
                    case HunterFilter.All:
                        Assert.AreEqual(initial - 1, Run.Beacons.Count);
                        Assert.False(Run.Beacons.Any(b => b.Position == opened.LabelPosition));
                        break;
                    case HunterFilter.Objectives:
                        Assert.AreEqual(Run.ObjectiveGoal + 1, Run.Beacons.Count);
                        Assert.True(Run.Beacons.All(b => b.Kind is Monolith or ExtractionPortal));
                        break;
                    case HunterFilter.Spawners:
                        Assert.AreEqual(Map.Spawners.Count(s => s.DungeonDoorIndex < 0), Run.Beacons.Count);
                        Assert.True(Run.Beacons.All(b => b.Kind == Spawner));
                        break;
                    default:
                        var kind = filter == HunterFilter.Ornate ? VaultChestKind.Ornate :
                            filter == HunterFilter.Gilded ? VaultChestKind.Gilded : VaultChestKind.Living;
                        Assert.True(Run.Beacons.All(b => b.Kind == Chest && b.ChestKind == kind));
                        Assert.AreEqual(Game.World.Objects.Count(o => o.Available && o.VaultKind == Chest &&
                            Map.Chests[o.VaultIndex].Kind == kind), Run.Beacons.Count);
                        break;
                }
            }
            Assert.AreEqual(1, pulses.Count);
            Game.Rig.Motor.Teleport(Map.PlayerSpawn);
            Game.ShowPanel(PanelId.Bingo);
            yield return null;
            Assert.AreEqual(10, Game.Rig.HunterSeconds);
            Game.ShowPanel(PanelId.None);
            // Use controlled game time so this does not wait ten wall-clock seconds.
            float previous = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .1f;
                for (int i = 0; i < 50; ++i) yield return null;
                Assert.That(Run.HunterSeconds, Is.InRange(4.5f, 5.5f));
                for (int i = 0; i < 55; ++i) yield return null;
                Assert.Zero(Run.HunterSeconds);
                Assert.IsEmpty(Run.Beacons);
            }
            finally { Time.captureDeltaTime = previous; }
        }

        [Test]
        public void BountyRerollsChangeTasksAndOnlyTheTablePaysOnceAcrossReloads()
        {
            StartHero(Class.Vanguard, seed: 0);
            Assert.AreEqual(3, Hero.Bounties.Select(b => b.Kind).Distinct().Count());
            Assert.False(Game.RerollBounty(0));
            Use(WorldObjectKind.BountyTable);
            Assert.False(Game.ClaimBounty(0));
            Assert.False(Game.RerollBounty(-1));
            Assert.False(Game.RerollBounty(3));
            int events = 0;
            Game.Events.Subscribe<BountyEvent>(e => { if (e.Kind == BountyEventKind.Rerolled) events++; });
            for (int i = 0; i < 100; ++i)
            {
                var old = Hero.Bounties.Select(b => b.Kind).ToArray();
                Game.Actions.Vault.RerollBounty(0);
                Assert.AreEqual(i + 1, events);
                CollectionAssert.DoesNotContain(old, Hero.Bounties[0].Kind);
                if (Hero.Bounties.Any(b => b.Kind == VaultProgressKind.Objectives)) break;
            }
            int index = Hero.Bounties.FindIndex(b => b.Kind == VaultProgressKind.Objectives);
            Assert.GreaterOrEqual(index, 0);
            int roll = Hero.BountyRoll;
            Reload();
            Assert.AreEqual(roll, Hero.BountyRoll);
            var contract = Hero.Bounties[index];
            Assert.AreEqual(VaultProgressKind.Objectives, contract.Kind);
            Assert.True(Game.OpenVault(0, VaultObjectiveKind.Monoliths));
            IgniteMonoliths();
            Assert.True(contract.Claimable);
            Assert.False(Game.ClaimBounty(index));
            Use(Prop(ExtractionPortal));
            Assert.True(Game.ClaimCrate());
            Assert.True(Game.ContinueSummary());
            Assert.False(Game.ClaimBounty(index));
            Use(WorldObjectKind.BountyTable);
            Assert.False(Game.RerollBounty(index));
            int gold = Hero.Gold;
            Game.Actions.Vault.ClaimBounty(index);
            Assert.True(contract.Claimed);
            Assert.False(Game.ClaimBounty(index));
            Assert.AreEqual(gold + contract.RewardGold, Hero.Gold);
            Assert.AreEqual(contract.RewardExperience, Hero.Experience + (Hero.Level == 2 ? 100 : 0));
            Reload();
            Use(WorldObjectKind.BountyTable);
            Assert.True(Hero.Bounties[index].Claimed);
            Assert.False(Game.ClaimBounty(index));
            Assert.AreEqual(gold + contract.RewardGold, Hero.Gold);
            Assert.True(Game.RerollBounty(index));
            Assert.False(Hero.Bounties[index].Claimed);
            Assert.Zero(Hero.Bounties[index].Progress);
        }

        static void Fill(List<ItemData> items, ItemGenerator generator)
        {
            while (items.Count < GameLimits.BagSize) items.Add(generator.Generate(1, Rarity.Common));
        }

        string[] AllIds() => Hero.Equipment.Where(i => !ItemData.IsEmpty(i)).Concat(Hero.Inventory)
            .Concat(Hero.PendingItems).Concat(Game.Data.Stash.Tabs.SelectMany(t => t.Items)).Select(i => i.Id).ToArray();

        [UnityTest]
        public IEnumerator LegacyTwoHandedSaveWithNoBagOrStashSpaceRecoversShieldExactlyOnce()
        {
            StartHero(Class.Vanguard);
            var generator = new ItemGenerator(314);
            var shield = Hero.Equipment[(int)Slot.OffHand];
            Hero.Equipment[(int)Slot.MainHand] = generator.Legendary(1, LegendaryPower.MagmaWaveOnSlam);
            Fill(Hero.Inventory, generator);
            foreach (var tab in Game.Data.Stash.Tabs) Fill(tab.Items, generator);
            var ids = AllIds();
            var storage = new SaveManager();
            Assert.True(storage.SaveStash(Game.Data.Stash));
            Assert.True(Game.ReturnToTitle());
            // Remove the trailing v2 character fields to load an actual pre-vault document.
            string path = Path.Combine(storage.DirectoryPath, "slot-0.json");
            string json = File.ReadAllText(path);
            int start = json.LastIndexOf(',', json.IndexOf("\"Bounties\""));
            int end = json.LastIndexOf('}', json.IndexOf("\"Options\""));
            File.WriteAllText(path, json.Remove(start, end - start));
            Assert.True(Game.Continue(0));
            Assert.True(ItemData.IsEmpty(Hero.Equipment[(int)Slot.OffHand]));
            Assert.AreEqual(shield.Id, Hero.PendingItems.Single().Id);
            Assert.False(Game.Rig.View.IsOffHandVisible);
            Assert.AreEqual(3, Hero.Bounties.Count);
            CollectionAssert.AreEquivalent(ids, AllIds());
            Reload();
            CollectionAssert.AreEquivalent(ids, AllIds());
            string sold = Hero.Inventory[0].Id;
            Game.ShowPanel(PanelId.Vendor);
            Game.Actions.Sell(0);
            yield return null;
            Assert.IsEmpty(Hero.PendingItems);
            Assert.AreEqual(shield.Id, Hero.Inventory.Last().Id);
            Assert.False(InventoryService.TryEquip(Hero, Hero.Inventory.Count - 1));
            Reload();
            CollectionAssert.AreEquivalent(ids.Where(id => id != sold), AllIds());
            Assert.IsEmpty(Hero.PendingItems);
        }

        [Test]
        public void FailedCrateSaveRollsBackItemGoldAndCurrencyAndPermitsRetry()
        {
            Enter();
            IgniteMonoliths();
            Use(Prop(ExtractionPortal));
            int gold = Hero.Gold;
            var currency = Hero.Currency.ToArray();
            // Force the real validator to reject the document without touching file permissions.
            var duplicate = Hero.Equipment[(int)Slot.MainHand];
            Hero.Inventory.Add(duplicate);
            Assert.False(Game.ClaimCrate());
            Assert.AreSame(duplicate, Hero.Inventory.Single());
            Assert.IsEmpty(Hero.PendingItems);
            Assert.AreEqual(gold, Hero.Gold);
            CollectionAssert.AreEqual(currency, Hero.Currency);
            Assert.False(Run.Summary.CrateClaimed);
            Assert.AreSame(Run.Summary, Hero.PendingVaultSummary);
            Assert.True(new SaveManager().Load(0).Character.PendingVaultSummary.CrateEarned);
            Hero.Inventory.Remove(duplicate);
            Assert.True(Game.ClaimCrate());
            Assert.AreEqual(1, Hero.Inventory.Count);
            Assert.AreEqual(gold + 100, Hero.Gold);
            Assert.IsNull(new SaveManager().Load(0).Character.PendingVaultSummary);
        }

        [UnityTest]
        public IEnumerator InterruptedSummaryThenFullBagClaimSurvivesTwoColdStarts()
        {
            Enter();
            Fill(Hero.Inventory, new ItemGenerator(930));
            var ids = AllIds().ToList();
            IgniteMonoliths();
            Use(Prop(ExtractionPortal));
            Assert.True(Run.Summary.CrateEarned);
            int gold = Hero.Gold, orbs = Hero.Currency[(int)CurrencyOrbId.Exalted];
            yield return LoadScene();
            Assert.True(Game.Continue(0));
            Assert.AreEqual(PanelId.VaultSummary, Game.UI.Panel);
            Assert.AreSame(Hero.PendingVaultSummary, Run.Summary);
            Assert.False(Game.ContinueSummary());
            Assert.False(Game.OpenVault());
            Assert.True(Game.ClaimCrate());
            string reward = Hero.PendingItems.Single().Id;
            ids.Add(reward);
            Assert.False(Game.ClaimCrate());
            yield return LoadScene();
            Assert.True(Game.Continue(0));
            Assert.AreEqual(GameState.Sanctuary, Game.State);
            Assert.IsNull(Hero.PendingVaultSummary);
            Assert.IsNull(Run.Summary);
            Assert.False(Game.ClaimCrate());
            Assert.AreEqual(gold + 100, Hero.Gold);
            Assert.AreEqual(orbs + 1, Hero.Currency[(int)CurrencyOrbId.Exalted]);
            CollectionAssert.AreEquivalent(ids, AllIds());
            Assert.AreEqual(reward, Hero.PendingItems.Single().Id);
            Use(WorldObjectKind.Stash);
            Game.Actions.Deposit(0, 0);
            yield return null;
            Assert.IsEmpty(Hero.PendingItems);
            Assert.AreEqual(reward, Hero.Inventory.Last().Id);
            Reload();
            CollectionAssert.AreEquivalent(ids, AllIds());
            Assert.IsEmpty(Hero.PendingItems);
            Assert.AreEqual(reward, Hero.Inventory.Last().Id);
        }
    }
}
