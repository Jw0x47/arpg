using System;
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
            if (extracted) Track(Extractions);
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
                Enter(ActId.Sanctuary);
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
                    Elixir(Chests, e.Position, 6);
                    break;
                case VaultInteractionKind.CoinPile:
                    Track(CoinPiles);
                    VaultGold(rolls.Range(30, 61) + level * 2);
                    Elixir(CoinPiles, e.Position, 8);
                    break;
                case VaultInteractionKind.VaultOre:
                    Track(VaultOres);
                    Hero.Scrap += 5;
                    Hero.VeiledCrystals += 2;
                    Hero.Currency[(int)CurrencyOrbId.SocketChisel]++;
                    UI.Notify("Vault ore  •  5 Scrap, 2 Veiled Crystals and a Socket Chisel");
                    Elixir(VaultOres, e.Position, 8);
                    break;
            }
        }

        void VaultGold(int gold)
        {
            run.Gold += gold;
            Hero.Gold += gold;
            UI.Notify($"+{gold} gold");
        }

        void OpenChest(VaultChestKind kind, Vector3 position, int level)
        {
            switch (kind)
            {
                case VaultChestKind.Wooden:
                    Track(WoodenChests);
                    VaultGold(rolls.Range(5, 16) + level);
                    World.Drop(items.RollDrop(level, MonsterRank.Normal), position);
                    Relic(ScavengerItemId.CrimsonGoblet);
                    break;
                case VaultChestKind.Ornate:
                    Track(OrnateChests);
                    World.Drop(items.Generate(level, rolls.Chance(.22f) ? Rarity.Legendary : Rarity.Rare), position);
                    var orb = (CurrencyOrbId)rolls.Range((int)CurrencyOrbId.Chaos, (int)CurrencyOrbId.SocketChisel + 1);
                    Hero.Currency[(int)orb]++;
                    UI.Notify("Ornate  •  +1 " + orb);
                    Relic(ScavengerItemId.CrimsonGoblet);
                    break;
                case VaultChestKind.Gilded:
                    Track(GildedChests);
                    Hero.ArcaneDust += 5;
                    Hero.VeiledCrystals += 2;
                    for (int i = 0; i < 3; i++) Hero.Currency[rolls.Range(0, GameLimits.CurrencyTypes)]++;
                    VaultGold(rolls.Range(45, 86) + 2 * level);
                    Relic(ScavengerItemId.GildedIdol);
                    break;
                case VaultChestKind.Living:
                    Track(LivingChests);
                    int xp = 40 + level * 5;
                    run.Experience += xp;
                    ProgressionService.GainXP(Hero, xp);
                    Hero.Currency[(int)CurrencyOrbId.Essence]++;
                    string skill = UnlockGem(Hero.Skills);
                    string support = UnlockGem(Hero.Supports);
                    bool shard = Hero.PassiveNodes.Count + Hero.PassivePoints < GameLimits.PassiveNodes && rolls.Chance(.33f);
                    if (shard) Hero.PassivePoints++;
                    RefreshStats();
                    UI.Notify($"+{xp} XP • Essence{skill}{support}" + (shard ? " • +1 passive" : ""));
                    Relic(ScavengerItemId.LivingSpore);
                    break;
                case VaultChestKind.Altar:
                    Track(AltarChests);
                    float chance = rolls.NextFloat();
                    World.Drop(items.Generate(level, chance < .1f ? Rarity.Mythic :
                        chance < .4f ? Rarity.Set : Rarity.Legendary), position);
                    break;
            }
        }

        string UnlockGem<T>(List<T> learned) where T : Enum
        {
            var options = new List<T>((T[])Enum.GetValues(typeof(T)));
            options.RemoveAll(learned.Contains);
            if (options.Count == 0) return "";
            var gem = options[rolls.Range(0, options.Count)];
            learned.Add(gem);
            return " • " + gem;
        }
    }
}
