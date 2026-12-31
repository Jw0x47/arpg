using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.Presentation;
using Ashenfall.World;
using UnityEngine;
using static Ashenfall.Core.VaultObjectiveKind;
using static Ashenfall.Core.VaultProgressKind;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        VaultRunSummaryData run;
        StatBlock blessings;
        readonly HashSet<int> pads = new(), rooms = new();
        readonly HashSet<(VaultInteractionKind, int)> consumed = new();
        readonly HashSet<int> finishedCages = new();
        VaultUiData Vault => Data.Vault;
        bool Running => run != null && Playing && Combat.IsAlive;

        static string ThemeDisplayName(VaultTheme theme) => theme switch
        {
            VaultTheme.SunkenCrypts => "Sunken Crypts",
            VaultTheme.FrostspireCaverns => "Frostspire Caverns",
            VaultTheme.CinderforgeFoundry => "Cinderforge Foundry",
            VaultTheme.VerdantOvergrowth => "Verdant Overgrowth",
            _ => "Astral Citadel"
        };

        public bool OpenVault(int? seed = null, VaultObjectiveKind? objective = null, VaultTheme? theme = null)
        {
            if (Hero?.Act != ActId.Sanctuary || !Combat.IsAlive ||
                (State != GameState.Sanctuary && !AtAltar && !At(PanelId.BountyTable)) ||
                (objective.HasValue && (uint)objective.Value > (uint)GuardianHunt) ||
                (theme.HasValue && (uint)theme.Value > (uint)VaultTheme.AstralCitadel)) return false;

            if (Hero.SelectedVaultObjective >= 0) objective ??= (VaultObjectiveKind)Hero.SelectedVaultObjective;
            if (Hero.SelectedVaultTheme >= 0) theme ??= (VaultTheme)Hero.SelectedVaultTheme;
            int next = seed ?? unchecked(Current.Seed + Hero.VaultRoll * 7919);
            Hero.VaultRoll++;
            Enter(DungeonGenerator3D.GenerateVault(next, objective, theme: theme));
            Save();
            return true;
        }

        void BeginVault()
        {
            // A rare bonus encounter at a guarded cluster. Use an independent stream so
            // entering the same seed always yields the same layout and encounter.
            var encounter = new DeterministicRng(Layout.Seed ^ 0x3dab);
            if (encounter.Chance(.125f))
            {
                var guard = Layout.Spawns.First(s => s.Rank == MonsterRank.Normal);
                Layout.Spawns.Add(new MonsterSpawnData { Archetype = MonsterArchetype.TreasureGoblin,
                    Position = guard.Position + Vector3.right * 1.6f });
            }
            run = new VaultRunSummaryData { Objective = Layout.Objective, Seed = Layout.Seed };
            Vault.RemainingSeconds = GameLimits.VaultSeconds;
            Vault.Bingo = VaultChallenges.GenerateBingo(Layout.Seed);
            Vault.ObjectiveGoal = Layout.Objective switch
            {
                Monoliths => Layout.ObjectiveProps.Count(p => p.Kind == VaultInteractionKind.Monolith),
                Braziers => Layout.ObjectiveProps.Count(p => p.Kind == VaultInteractionKind.Brazier),
                ElixirRush => Layout.ElixirGoal,
                ScavengerHunt => 0,
                _ => 1
            };
            if (Layout.Objective == ScavengerHunt)
                foreach (int need in Layout.ScavengerNeeds) Vault.ObjectiveGoal += need;
            Rig.HunterEnabled = true;
        }

        void ResetVault()
        {
            if (Rig) Rig.HunterEnabled = false;
            if (Layout?.IsVault == true)
            {
                blessings = default;
                RefreshStats();
            }
            run = null;
            Data.Vault = new VaultUiData();
            pads.Clear();
            rooms.Clear();
            consumed.Clear();
            finishedCages.Clear();
        }

        void RefreshHunter()
        {
            Vault.HunterSeconds = Rig.HunterSeconds;
            if (Vault.HunterSeconds > 0) World.CollectHunterBeacons(Hero.HunterFilter, Vault.Beacons);
            else Vault.Beacons.Clear();
        }

        // WorldRuntime ticks its own triggers. This clock advances only in gameplay.
        public void TickVault(float seconds)
        {
            if (!Running || seconds <= 0 || float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            var feed = Vault.PlunderFeed;
            for (int i = feed.Count - 1; i >= 0; i--)
                if ((feed[i].RemainingSeconds -= seconds) <= 0) feed.RemoveAt(i);
            if (!Data.Options.RelaxedVaultTimer)
            {
                seconds = Mathf.Min(seconds, Vault.RemainingSeconds);
                Vault.RemainingSeconds -= seconds;
            }
            run.ElapsedSeconds += seconds;
            if (Vault.RemainingSeconds <= 0)
            {
                FinishVault(false, true);
                return;
            }
            for (int i = 0; i < Layout.Rooms.Count; i++)
            {
                var room = Layout.Rooms[i];
                if (room.Tier is not (VaultRoomTier.Challenge or VaultRoomTier.Omega)) continue;
                var delta = Rig.transform.position - room.Center;
                if (Mathf.Abs(delta.x) < room.Size.x/2 && Mathf.Abs(delta.z) < room.Size.z/2 && rooms.Add(i))
                    Track(room.Tier == VaultRoomTier.Omega ? OmegaRooms : ChallengeRooms);
            }
        }

        string VaultHint()
        {
            if (Vault.ObjectiveComplete) return "Extract at the Entry Portal to claim your crate.";
            return Layout.Objective switch
            {
                Monoliths => "Ignite the monoliths. Use H with the Objectives filter to find them.",
                Braziers => "Hold each lit brazier for 8s within 9m or defeat both waves.",
                ScavengerHunt => "Goblets from Wooden or Ornate, Idols from Gilded, Spores from Living and Runic Geodes from Vault Ore. Turn in at Entry.",
                GuardianHunt => "Defeat the Guardian in the northern Sanctum.",
                _ => "Collect elixir from treasure. Touch the Purple Lodestone at 100% to extract."
            };
        }

        void VaultInteraction(VaultInteractionEvent e)
        {
            if (e.Kind == VaultInteractionKind.VaultPortal && State == GameState.Sanctuary)
            {
                OpenVault();
                return;
            }
            if (e.Kind == VaultInteractionKind.BountyTable && State == GameState.Sanctuary)
            {
                ShowPanel(PanelId.BountyTable);
                return;
            }
            if (!Running) return;
            switch (e.Kind)
            {
                case VaultInteractionKind.Updraft:
                    Rig.Motor.LaunchUpdraft(Layout.Updrafts[e.Index].LaunchHeight);
                    if (pads.Add(e.Index)) Track(Updrafts);
                    break;
                case VaultInteractionKind.Hourglass when consumed.Add((e.Kind, e.Index)):
                    Vault.RemainingSeconds += GameLimits.HourglassSeconds;
                    GrantPotionCharge();
                    UI.Notify("Clockwork Hourglass  •  +01:30");
                    break;
                case VaultInteractionKind.DungeonDoor when consumed.Add((e.Kind, e.Index)):
                    Track(DungeonDoors);
                    UI.Notify("Skull gate opened  •  Champion chamber");
                    break;
                case VaultInteractionKind.Monolith when Layout.Objective == Monoliths && consumed.Add((e.Kind, e.Index)):
                    ProgressObjective(1);
                    break;
                case VaultInteractionKind.ScavengerAltar when Layout.Objective == ScavengerHunt:
                    if (Vault.ObjectiveProgress == Vault.ObjectiveGoal) ProgressObjective(0, true);
                    else UI.Notify("Relics missing  •  Check the scavenger checklist");
                    break;
                case VaultInteractionKind.Lodestone when Layout.Objective == ElixirRush &&
                    Vault.ObjectiveProgress == Vault.ObjectiveGoal:
                    ProgressObjective(0, true);
                    FinishVault(true);
                    break;
                case VaultInteractionKind.ExtractionPortal:
                    FinishVault(true);
                    break;
            }
        }

        void BrazierCompleted(int index)
        {
            if (Running && Layout.Objective == Braziers && consumed.Add((VaultInteractionKind.Brazier, index)))
                ProgressObjective(1);
        }

        void PatronCompleted(int index)
        {
            if (!Running || !consumed.Add((VaultInteractionKind.PatronAltar, index))) return;
            var patron = Layout.Altars[index].Patron;
            string bonus;
            switch (patron)
            {
                case PatronId.Ember: blessings.DamagePercent += 25; bonus = "+25% damage"; break;
                case PatronId.Rime: blessings.Armor += 100; bonus = "+100 armor"; break;
                case PatronId.Storm: blessings.MoveSpeedPercent += 20; bonus = "+20% speed"; break;
                default: blessings.LifeLeech += 5; bonus = "+5% leech"; break;
            }
            RefreshStats();
            Track(PatronBlessings);
            UI.Notify($"{patron}  •  {bonus} until exit  •  Altar chest revealed");
        }

        void ProgressObjective(int amount, bool turnIn = false)
        {
            if (Vault.ObjectiveComplete) return;
            Vault.ObjectiveProgress = Mathf.Min(Vault.ObjectiveGoal, Vault.ObjectiveProgress + amount);
            if (Vault.ObjectiveProgress == Vault.ObjectiveGoal)
            {
                if (Layout.Objective is not (ElixirRush or ScavengerHunt) || turnIn)
                {
                    Vault.ObjectiveComplete = true;
                    Track(Objectives);
                    UI.Notify("Objective complete  •  Extract to earn a vault crate");
                }
                else if (Layout.Objective == ElixirRush)
                {
                    World.EnableLodestone();
                    var stone = Layout.ObjectiveProps.Find(p => p.Kind == VaultInteractionKind.Lodestone);
                    Events.Publish(new VaultEffectEvent(Cue.Lodestone, stone.Position));
                    UI.Notify("Elixir full  •  Touch the Purple Lodestone to extract");
                }
            }
            Events.Publish(new ObjectiveProgressEvent { Objective = Layout.Objective, Progress = Vault.ObjectiveProgress,
                Goal = Vault.ObjectiveGoal, Complete = Vault.ObjectiveComplete });
        }

        void Elixir(VaultProgressKind kind, Vector3 position, int amount)
        {
            if (Layout.Objective != ElixirRush || Vault.ObjectiveProgress >= Vault.ObjectiveGoal) return;
            Events.Publish(new VaultEffectEvent(Cue.Elixir, position));
            ProgressObjective(amount * (Layout.ElixirJackpot == kind ? 4 : 1));
        }

        void Relic(ScavengerItemId id)
        {
            int i = (int)id;
            if (Layout.Objective != ScavengerHunt || Vault.ScavengerCounts[i] >= Layout.ScavengerNeeds[i]) return;
            ++Vault.ScavengerCounts[i];
            ProgressObjective(1);
            string name = id == ScavengerItemId.ChampionCrest ? "Runic Geode" : id.ToString();
            UI.Notify($"Scavenged  •  {name}  {Vault.ScavengerCounts[i]} / {Layout.ScavengerNeeds[i]}");
        }

        void Spawner(SpawnerEvent e)
        {
            if (!Running || e.Kind is not (SpawnerEventKind.Shattered or SpawnerEventKind.Fizzled) ||
                !finishedCages.Add(e.SpawnerIndex)) return;
            if (e.Kind == SpawnerEventKind.Fizzled) Track(SpawnersFizzled);
            else
            {
                Hero.Currency[(int)CurrencyOrbId.Essence]++;
                run.SpawnersShattered++;
                Track(SpawnersShattered);
                UI.Notify("Cage shattered  •  +1 Essence");
            }
        }
    }
}
