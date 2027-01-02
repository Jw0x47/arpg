using Ashenfall.Combat;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Presentation;
using Ashenfall.Progression;
using UnityEngine;
using static Ashenfall.Core.VaultProgressKind;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        void EnsureBounties()
        {
            Hero.Bounties ??= new List<BountyData>();
            Hero.Bounties.RemoveAll(b => !VaultChallenges.IsGoal(b.Kind));
            while (Hero.Bounties.Count < GameLimits.BountySlots)
            {
                Hero.Bounties.Add(NextBounty());
                ReportBounty(Hero.Bounties.Count - 1, BountyEventKind.Rolled);
            }
        }

        BountyData NextBounty() => VaultChallenges.RollBounty(Current.Seed, Hero.BountyRoll++, Hero.Bounties);

        void ReportBounty(int index, BountyEventKind kind) =>
            Events.Publish(new BountyEvent { Index = index, Kind = kind, Bounty = Hero.Bounties[index] });

        void Track(VaultProgressKind kind)
        {
            if (VaultChallenges.Advance(Vault.Bingo, kind))
                Events.Publish(new BingoUpdatedEvent { Card = Vault.Bingo });
            for (int i = 0; i < Hero.Bounties.Count; ++i)
            {
                var bounty = Hero.Bounties[i];
                if (bounty.Kind != kind || bounty.Claimed || bounty.Claimable) continue;
                ++bounty.Progress;
                ReportBounty(i, BountyEventKind.Progressed);
            }
        }

        bool AtTable(int index) => At(PanelId.BountyTable) && Hero.Act == ActId.Sanctuary &&
            (uint)index < Hero.Bounties.Count;

        public bool RerollBounty(int index)
        {
            if (!AtTable(index) || Hero.Bounties[index].Claimable) return false;
            var old = Hero.Bounties[index];
            Hero.Bounties[index] = NextBounty();
            if (!Save())
            {
                Hero.Bounties[index] = old;
                Hero.BountyRoll--;
                return false;
            }
            ReportBounty(index, BountyEventKind.Rerolled);
            return true;
        }

        public bool ClaimBounty(int index)
        {
            if (!AtTable(index) || !Hero.Bounties[index].Claimable) return false;
            var bounty = Hero.Bounties[index];
            var before = (Hero.Gold, Hero.Experience, Hero.Level, Hero.ParagonLevel, Hero.PassivePoints);
            bounty.Claimed = true;
            Hero.Gold += bounty.RewardGold;
            ProgressionService.GainXP(Hero, bounty.RewardExperience);
            if (!Save())
            {
                (Hero.Gold, Hero.Experience, Hero.Level, Hero.ParagonLevel, Hero.PassivePoints) = before;
                bounty.Claimed = false;
                return false;
            }
            RefreshStats();
            ReportBounty(index, BountyEventKind.Claimed);
            return true;
        }

        void FinishVault(bool extracted, bool timedOut = false)
        {
            if (run == null) return;
            if (extracted)
            {
                Track(Extractions);
                run.ExtractionBonusXp = run.Experience / 2;
                ProgressionService.GainXP(Hero, run.ExtractionBonusXp);
                RefreshStats();
            }
            var summary = run;
            run = null;
            summary.RemainingSeconds = Vault.RemainingSeconds;
            summary.Extracted = extracted;
            summary.TimedOut = timedOut;
            summary.ObjectiveComplete = Vault.ObjectiveComplete;
            summary.BingoLines = VaultChallenges.CountLines(Vault.Bingo);
            summary.CrateTier = VaultChallenges.CrateTier(summary.BingoLines);
            summary.CrateEarned = extracted && summary.ObjectiveComplete;
            if (summary.CrateEarned) Hero.PendingVaultSummary = summary;
            Vault.Summary = summary;
            Rig.HunterEnabled = false;
            RefreshHunter();
            Pause(GameState.Paused, PanelId.VaultSummary);
            Save();
            Events.Publish(new VaultCompletedEvent { Summary = summary });
        }

        void RestoreSummary()
        {
            // JsonUtility may deserialize a null inline class as a default instance.
            var pending = Hero.PendingVaultSummary;
            if (pending == null || !pending.CrateEarned || pending.CrateClaimed) return;
            Vault.Summary = pending;
            Pause(GameState.Paused, PanelId.VaultSummary);
        }

        public bool ClaimCrate()
        {
            var summary = Vault.Summary;
            if (!At(PanelId.VaultSummary) || summary == null || !summary.CrateEarned || summary.CrateClaimed)
                return false;
            int tier = (int)summary.CrateTier;
            var quality = summary.CrateTier switch
            {
                CompletionCrateTier.Omega => Rarity.Mythic,
                CompletionCrateTier.Gilded => Rarity.Legendary,
                _ => Rarity.Rare
            };
            var item = new ItemGenerator(summary.Seed ^ 0x3cf5).Generate(Hero.Level, quality);
            summary.CrateClaimed = true;
            Hero.PendingVaultSummary = null;
            bool delivered = InventoryService.TryAdd(Hero, item);
            if (!delivered) Hero.PendingItems.Add(item);
            Hero.Gold += 100 * (tier + 1);
            Hero.Currency[(int)CurrencyOrbId.Exalted] += tier + 1;
            if (!Save())
            {
                (delivered ? Hero.Inventory : Hero.PendingItems).Remove(item);
                Hero.Gold -= 100 * (tier + 1);
                Hero.Currency[(int)CurrencyOrbId.Exalted] -= tier + 1;
                summary.CrateClaimed = false;
                Hero.PendingVaultSummary = summary;
                return false;
            }
            UI.Notify(delivered ? $"Received  •  {item.Name} + gold and orbs" : "Gear reserved until bag space opens  •  Gold and orbs delivered");
            var eye = Data.Camera.transform;
            Events.Publish(new VaultEffectEvent(Cue.Crate, eye.position + eye.forward * 3));
            return true;
        }

        public bool ContinueSummary()
        {
            var summary = Vault.Summary;
            if (State != GameState.Paused || UI.Panel != PanelId.VaultSummary || summary == null ||
                (summary.CrateEarned && !summary.CrateClaimed)) return false;
            if (Hero.IsDead) Pause(GameState.Dead);
            else
            {
                Enter();
                Save();
            }
            return true;
        }

        void VaultLoot(VaultLootEvent e)
        {
            if (!Running || !consumed.Add((e.Kind, e.Index))) return;
            int level = Monsters.Level;
            switch (e.Kind)
            {
                case VaultInteractionKind.Chest:
                    ++run.ChestsOpened;
                    Track(Chests);
                    OpenChest(e.ChestKind, e.Position, level);
                    var source = e.ChestKind switch
                    {
                        VaultChestKind.Ornate => OrnateChests,
                        VaultChestKind.Gilded => GildedChests,
                        VaultChestKind.Living => LivingChests,
                        _ => Chests
                    };
                    Elixir(Layout.ElixirJackpot == Chests ? Chests : source, e.Position, 6);
                    break;
                case VaultInteractionKind.CoinPile:
                    Track(CoinPiles);
                    int coins = rolls.Range(35, 66) + level * 2;
                    VaultGold(coins);
                    PlunderXp(coins);
                    Elixir(CoinPiles, e.Position, 8);
                    break;
                case VaultInteractionKind.VaultOre:
                    Track(VaultOres);
                    int scrap = ScalePlunder(6), oreCrystals = ScalePlunder(2), chisels = ScalePlunder(1);
                    Hero.Scrap += scrap;
                    Hero.VeiledCrystals += oreCrystals;
                    Hero.Currency[(int)CurrencyOrbId.SocketChisel] += chisels;
                    Feed("Scrap", scrap, Color.white);
                    Feed("Veiled Crystals", oreCrystals, Color.cyan);
                    Feed("Socket Chisel", chisels, Color.yellow);
                    PlunderXp(45 + 4 * level);
                    Relic(ScavengerItemId.ChampionCrest);
                    Elixir(VaultOres, e.Position, 8);
                    break;
            }
        }

        int ScalePlunder(int amount) =>
            Mathf.RoundToInt(amount * (1f + Mathf.Max(0f, Data.Stats.PlunderBonusPercent) * .01f));

        void VaultGold(int gold)
        {
            gold = ScalePlunder(gold);
            run.Gold += gold;
            Hero.Gold += gold;
            Feed("Gold", gold, new Color(1, .8f, .25f));
        }

        void GrantPotionCharge()
        {
            if (Hero.FlaskCharges[0] >= CombatEngine.MaxCharges) return;
            Hero.FlaskCharges[0]++;
            Feed("Potion charge", 1, new Color(1, .4f, .4f));
        }

        void OpenChest(VaultChestKind kind, Vector3 position, int level)
        {
            float rarityBoost = Mathf.Clamp(Data.Stats.ItemRarityPercent * .001f, 0f, .12f);
            switch (kind)
            {
                case VaultChestKind.Wooden:
                    Track(WoodenChests);
                    VaultGold(rolls.Range(15, 26) + level);
                    PlunderXp(25 + 3 * level);
                    World.Drop(items.RollDrop(level, MonsterRank.Normal, Data.Stats.ItemRarityPercent), position);
                    Relic(ScavengerItemId.CrimsonGoblet);
                    break;
                case VaultChestKind.Ornate:
                    Track(OrnateChests);
                    World.Drop(items.Generate(level, rolls.Chance(.22f + rarityBoost) ? Rarity.Legendary : Rarity.Rare), position);
                    var orb = (CurrencyOrbId)rolls.Range((int)CurrencyOrbId.Chaos, (int)CurrencyOrbId.SocketChisel + 1);
                    Hero.Currency[(int)orb]++;
                    Feed(orb.ToString(), 1, Color.yellow);
                    PlunderXp(55 + 5 * level);
                    Relic(ScavengerItemId.CrimsonGoblet);
                    break;
                case VaultChestKind.Gilded:
                    Track(GildedChests);
                    int dust = ScalePlunder(5), gildedCrystals = ScalePlunder(2), orbs = ScalePlunder(3);
                    Hero.ArcaneDust += dust;
                    Hero.VeiledCrystals += gildedCrystals;
                    for (int i = 0; i < orbs; i++) Hero.Currency[rolls.Range(0, GameLimits.CurrencyTypes)]++;
                    Feed("Arcane Dust", dust, Color.white);
                    Feed("Veiled Crystals", gildedCrystals, Color.cyan);
                    Feed("Orbs", orbs, Color.yellow);
                    VaultGold(rolls.Range(50, 91) + 3 * level);
                    PlunderXp(60 + 5 * level);
                    Relic(ScavengerItemId.GildedIdol);
                    break;
                case VaultChestKind.Living:
                    Track(LivingChests);
                    PlunderXp(95 + 8 * level);
                    Hero.Currency[(int)CurrencyOrbId.Essence]++;
                    Feed("Essence", 1, Color.cyan);
                    GrantPotionCharge();
                    if (Hero.PassiveNodes.Count + Hero.PassivePoints < GameLimits.PassiveNodes && rolls.Chance(.4f))
                    {
                        Hero.PassivePoints++;
                        Feed("Passive point", 1, Color.green);
                    }
                    Relic(ScavengerItemId.LivingSpore);
                    break;
                case VaultChestKind.Altar:
                    Track(AltarChests);
                    PlunderXp(120 + 8 * level);
                    float chance = rolls.NextFloat();
                    World.Drop(items.Generate(level, chance < .1f + rarityBoost ? Rarity.Mythic :
                        chance < .4f - rarityBoost * .5f ? Rarity.Set : Rarity.Legendary), position);
                    break;
            }
        }

        void PlunderXp(int amount)
        {
            amount = ScalePlunder(amount);
            run.Experience += amount;
            int mastery = Hero.ParagonLevel;
            if (ProgressionService.GainXP(Hero, amount) > 0 || mastery != Hero.ParagonLevel) RefreshStats();
            Feed("Plunder XP", amount, new Color(.5f, 1, .65f));
        }

        void Feed(string label, int amount, Color color)
        {
            var feed = Vault.PlunderFeed;
            var row = feed.Find(entry => entry.Label == label);
            if (row == null) row = new PlunderFeedEntry { Label = label, Color = color };
            else feed.Remove(row);
            row.Amount += amount;
            row.RemainingSeconds = 2.4f;
            feed.Add(row);
            if (feed.Count > 6) feed.RemoveAt(0);
        }
    }
}
