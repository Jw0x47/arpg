using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using Ashenfall.Presentation;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        internal void RunVerification(string directory)
        {
            if (!automated) throw new InvalidOperationException("Requires isolated storage.");
            StartCoroutine(Verify(directory));
        }

        IEnumerator Verify(string directory)
        {
            bool failed = false;
            void Inspect(string message, string stack, LogType type)
            {
                if (type is LogType.Exception or LogType.Error or LogType.Assert) failed = true;
            }
            Application.logMessageReceived += Inspect;
            var routine = directory == null ? Smoke() : Showcase(directory);
            while (!failed)
            {
                try
                {
                    if (!routine.MoveNext()) break;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    failed = true;
                    break;
                }
                yield return routine.Current;
            }
            Application.logMessageReceived -= Inspect;
            if (Directory.Exists(storage.DirectoryPath)) Directory.Delete(storage.DirectoryPath, true);
            if (!failed)
                Debug.Log(directory == null ? "ASHENFALL_BATCH_SMOKE_PASS" : "ASHENFALL_VISUAL_SHOWCASE_PASS");
            Application.Quit(failed ? 1 : 0);
        }

        static void Require(bool condition, string step)
        {
            if (!condition) throw new InvalidOperationException("Verification failed: " + step);
        }

        void Aim(Vector3 feet, Vector3 target)
        {
            Rig.Motor.Teleport(feet);
            var angles = Quaternion.LookRotation(target - Data.Camera.transform.position).eulerAngles;
            Rig.SetLook(angles.y, Mathf.DeltaAngle(0, angles.x));
            Physics.SyncTransforms();
        }

        bool CastPrimary()
        {
            var eye = Data.Camera.transform;
            return Combat.TryCast(SkillSlot.LMB, eye.position, eye.forward);
        }

        // Use the same line of sight and distance constraints as the G key.
        void Use(WorldObject obj)
        {
            Aim(obj.transform.position - Vector3.forward * 2.3f, obj.LabelPosition);
            Require(World.Focus(Data.Camera.transform) == obj && Interact(), "Interact with " + obj.Prompt);
        }

        void Use(WorldObjectKind kind) => Use(World.Objects.First(obj => obj.Kind == kind && obj.Available));

        IEnumerator Smoke()
        {
            yield return null;
            Require(State == GameState.Title && NewGame(0, Class.Spellweaver, false, 701), "create");
            Require(State == GameState.Sanctuary && World.Targets.Count == 3, "sanctuary");
            var dummy = World.Targets[1];
            Aim(Layout.PlayerSpawn, dummy.Transform.position + Vector3.up);
            Require(CastPrimary() && Combat.ProjectileCount >= 3, "multishot");
            Combat.Tick(.4f);
            Require(dummy.Dps > 0, "training DPS");
            Use(World.Objects.First(obj => obj.name == "Lyra"));
            Require(UI.Panel == PanelId.Gems && Combat.Paused && Monsters.Paused && World.Paused, "gemcutter");
            Actions.LearnSkill(SkillId.ChainLightning);
            Actions.LearnSupport(SupportGemId.Chain);
            Actions.Socket(SkillSlot.E, SkillId.ChainLightning);
            Actions.Link(SkillSlot.E, SupportGemId.Chain);
            Require(Hero.SkillBar[3].Supports.Contains(SupportGemId.Chain) && Hero.Gold == 60, "gem purchase");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Quartermaster"));
            Actions.Buy(Data.Stock.FindIndex(item => item.Rarity == Rarity.Magic));
            Require(Hero.Inventory.Count == 1 && Hero.Gold < 60, "vendor");
            Actions.Sell(0);
            Require(Hero.Inventory.Count == 0, "sell");
            ShowPanel(PanelId.None);
            // Sell the starter coat to fund a roll after the two gem purchases.
            ShowPanel(PanelId.Inventory);
            Actions.Unequip(Slot.Chest);
            Require(Hero.Inventory.Count == 1, "unequip");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Quartermaster"));
            Actions.Sell(0);
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Vesper"));
            Actions.Gamble(Slot.Helm);
            Require(Hero.Inventory.Count == 1 && Hero.Inventory[0].Slot == Slot.Helm, "gamble");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Brom"));
            Actions.Craft(0, CurrencyOrbId.SocketChisel, EssenceType.Ember);
            Require(Hero.Inventory[0].Sockets == 1 && Hero.Currency[(int)CurrencyOrbId.SocketChisel] == 0, "craft");
            Actions.Salvage(0);
            Require(Hero.Inventory.Count == 0 && Hero.Scrap > 0, "salvage");
            ShowPanel(PanelId.None);
            Use(WorldObjectKind.Waypoint);
            Actions.Travel(ActId.SunkenCatacombs);
            Require(Save() && ReturnToTitle() && Continue(0) && Current.Seed == 701 &&
                Hero.SkillBar[3].Skill == SkillId.ChainLightning, "continue");

            var pack = Monsters.Monsters.First(m => m.Data.Rank == MonsterRank.Champion);
            Aim(pack.transform.position + Vector3.back * 5, pack.transform.position + Vector3.up * pack.Height * .5f);
            for (int shot = 0; shot < 15 && pack.IsAlive; shot++)
            {
                Require(CastPrimary(), "attack champion");
                Combat.Tick(.65f);
            }
            Require(!pack.IsAlive && Hero.Experience > 0 && World.Loot.Count > 0, "kill with skill");
            for (int act = 1; act <= 3; act++)
            {
                if (act > 1) Require(Travel((ActId)act), "waypoint " + act);
                Require(Hero.Floor == 1 && Hero.Act == (ActId)act && State == GameState.Dungeon, "entrance");
                Use(WorldObjectKind.Exit);
                Require(Hero.Floor == 2 && !World.GateOpen, "sealed floor");
                yield return null;
                Defeat(Monsters.Monsters.First(m => m.Data.Rank == MonsterRank.Rare));
                Require(World.GateOpen, "rare warden");
                VerifyBoss();
                Require(Hero.DefeatedBosses.Count == act, "boss progress");
                yield return null;
            }
            for (int tier = 1; tier <= 2; tier++)
            {
                Use(WorldObjectKind.MapDevice);
                if (tier == 1) Actions.RerollWaystone(0);
                Require(OpenRift(0) && State == GameState.Rift && Layout.Waystone.Tier == tier &&
                    World.RiftProgress == 0 && !World.GateOpen, "open rift");
                foreach (var enemy in Monsters.Monsters.ToArray())
                {
                    Defeat(enemy);
                    if (World.GateOpen) break;
                }
                Require(World.RiftProgress == 1 && World.GateOpen, "summon guardian");
                VerifyBoss();
                Require(Hero.Waystones.Single().Tier == tier + 1 && Hero.DefeatedBosses.Count == 4, "guardian reward");
                yield return null;
            }
            ShowPanel(PanelId.Passives);
            var life = Combat.MaxLife;
            Actions.Allocate(1);
            Require(Combat.MaxLife > life && Data.Nodes[1].Allocated, "passive");
            ShowPanel(PanelId.None);
            Use(WorldObjectKind.Stash);
            var id = Hero.Inventory[0].Id;
            Actions.Deposit(2, 0);
            ShowPanel(PanelId.None);
            FatalBlow();
            Require(Respawn() && Combat.IsAlive && ReturnToTitle(), "normal respawn");
            Require(NewGame(1, Class.Vanguard, true, 19), "hardcore");
            Use(WorldObjectKind.Stash);
            Actions.Withdraw(2, 0);
            Require(Hero.Inventory.Single().Id == id, "shared stash");
            ShowPanel(PanelId.None);
            FatalBlow();
            Require(!Respawn() && ReturnToTitle() && !Continue(1) && Data.Saves[1].Character.IsDead, "memorial");
            yield return null;
            Require(FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1 &&
                FindObjectsByType<WorldRuntime>(FindObjectsSortMode.None).Length == 1, "session teardown");
            Debug.Log("Six floors, three wardens, three act bosses, two rifts, five boss pickups, stash and memorial verified.");
            foreach (var frame in VerifyVaults()) yield return frame;
        }

        void FatalBlow()
        {
            Combat.TakeDamage(new CombatHitInfo { Faction = Faction.Enemy, Damage = 100000, Flags = HitFlags.DamageOverTime });
            Require(State == GameState.Dead, "death");
        }

        void Defeat(MonsterActor actor)
        {
            actor.TakeDamage(new CombatHitInfo
            {
                Source = Rig.gameObject, Faction = Faction.Player, Damage = actor.MaxLife, Flags = HitFlags.DamageOverTime
            });
            Require(!actor.IsAlive, "kill " + actor.DisplayName);
        }

        void VerifyBoss()
        {
            var boss = Monsters.Monsters.Single(m => m.IsBoss);
            int previousDrops = World.Loot.Count;
            Defeat(boss);
            Require(State == GameState.Victory && ContinueVictory(), "victory");
            var rewards = World.Loot.Skip(previousDrops).OrderByDescending(l => l.Item.Rarity);
            if (boss.Data.Boss == BossId.AstralRiftGuardian)
                Require(rewards.Any(l => l.Item.Rarity is Rarity.Legendary or Rarity.Mythic), "guardian treasure");
            var drop = rewards.First();
            foreach (var loot in World.Loot) loot.Land();
            int count = Hero.Inventory.Count;
            Use(drop.Interaction);
            Require(Hero.Inventory.Count == count + 1, "claim treasure");
            Use(WorldObjectKind.Exit);
            Require(State == GameState.Sanctuary, "return");
        }

        WorldObject VaultProp(VaultInteractionKind kind) =>
            World.Objects.First(obj => obj.Available && obj.VaultKind == kind);

        WorldObject Chest(VaultChestKind kind) => World.Objects.First(obj => obj.Available &&
            obj.VaultKind == VaultInteractionKind.Chest && Layout.Chests[obj.VaultIndex].Kind == kind);

        void ClearDefenders()
        {
            foreach (var mob in Monsters.Monsters.Where(m => !m.IsBoss && m.IsAlive).ToArray()) Defeat(mob);
        }

        IEnumerable VerifyVaults()
        {
            Require(NewGame(2, Class.Vanguard, false, 0), "vault hero");
            Use(WorldObjectKind.BountyTable);
            Require(UI.Panel == PanelId.BountyTable && Hero.Bounties.Count == 3, "bounty table");
            for (int i = 0; i < 100 && !Hero.Bounties.Any(b => b.Kind == VaultProgressKind.Objectives); ++i)
                Require(RerollBounty(0), "reroll");
            int bounty = Hero.Bounties.FindIndex(b => b.Kind == VaultProgressKind.Objectives);
            Require(bounty >= 0 && !ClaimBounty(bounty), "unearned bounty");
            ShowPanel(PanelId.None);
            foreach (VaultObjectiveKind kind in Enum.GetValues(typeof(VaultObjectiveKind)))
            {
                int level = Hero.Level;
                Require(OpenVault(0, kind) && Layout.IsVault && Monsters.Level == level && !Travel(ActId.Sanctuary),
                    "vault entry " + kind);
                Require(Vault.RemainingSeconds == 900 && Vault.Bingo.Tiles.Length == 9, "vault HUD");
                ShowPanel(PanelId.Bingo);
                TickVault(1);
                Require(UI.Panel == PanelId.Bingo && Vault.RemainingSeconds == 900, "Bingo pause");
                ShowPanel(PanelId.None);
                Data.Options.RelaxedVaultTimer = true;
                TickVault(1);
                Require(Vault.RemainingSeconds == 900, "relaxed timer");
                Data.Options.RelaxedVaultTimer = false;
                TickVault(1);
                Use(VaultProp(VaultInteractionKind.Hourglass));
                Require(Vault.RemainingSeconds == 989, "hourglass");
                Actions.Vault.HunterPulse();
                Require(Vault.Beacons.Count > 0, "hunter");
                Actions.Vault.CycleHunterFilter();
                Require(Vault.Beacons.Count > 0 && Vault.Beacons.All(b => b.Kind != VaultInteractionKind.Chest), "hunter filter");
                Hero.HunterFilter = HunterFilter.All;
                switch (kind)
                {
                    case VaultObjectiveKind.Monoliths:
                        Use(VaultProp(VaultInteractionKind.DungeonDoor));
                        Use(Chest(VaultChestKind.Ornate));
                        Use(Chest(VaultChestKind.Ornate));
                        FrameView(World.VaultView(3));
                        TickVault(.01f);
                        FrameView(World.OmegaShowcase);
                        TickVault(.01f);
                        Use(VaultProp(VaultInteractionKind.PatronAltar));
                        ClearDefenders();
                        Require(blessings.DamagePercent > 0, "blessing");
                        Use(Chest(VaultChestKind.Altar));
                        Require(World.Loot.Last().Item.Rarity >= Rarity.Legendary &&
                            World.Loot.Last().Item.Level == level, "altar reward");
                        int essence = Hero.Currency[(int)CurrencyOrbId.Essence];
                        World.Targets.First(t => t.Kind == TargetKind.Spawner).TakeDamage(new CombatHitInfo { Damage = 100 });
                        Require(Hero.Currency[(int)CurrencyOrbId.Essence] == essence + 1, "shatter");
                        foreach (var obj in World.Objects.Where(o => o.VaultKind == VaultInteractionKind.Monolith).ToArray())
                            Use(obj);
                        break;
                    case VaultObjectiveKind.Braziers:
                        for (int i = 0; i < Vault.ObjectiveGoal; ++i)
                        {
                            Use(VaultProp(VaultInteractionKind.Brazier));
                            ClearDefenders();
                            Require(Vault.ObjectiveProgress == i, "defend second wave");
                            ClearDefenders();
                            Require(Vault.ObjectiveProgress == i + 1, "brazier defended");
                        }
                        break;
                    case VaultObjectiveKind.ElixirRush:
                        Use(VaultProp(VaultInteractionKind.CoinPile));
                        Use(VaultProp(VaultInteractionKind.VaultOre));
                        foreach (var obj in World.Objects.Where(o => o.Available && o.VaultKind == VaultInteractionKind.Chest).ToArray())
                        {
                            obj.Interact(Rig.gameObject);
                            if (World.LodestoneEnabled) break;
                        }
                        Require(World.LodestoneEnabled && !Vault.ObjectiveComplete, "lodestone revealed");
                        Rig.Motor.Teleport(VaultProp(VaultInteractionKind.Lodestone).transform.position);
                        World.TickVault(.01f);
                        break;
                    case VaultObjectiveKind.ScavengerHunt:
                        Use(VaultProp(VaultInteractionKind.ScavengerAltar));
                        Require(!Vault.ObjectiveComplete, "turn-in requires relics");
                        int skills = Hero.Skills.Count, supports = Hero.Supports.Count;
                        for (int i = 0; i < 2; ++i)
                        {
                            Use(Chest(VaultChestKind.Ornate));
                            Use(Chest(VaultChestKind.Gilded));
                            Use(Chest(VaultChestKind.Living));
                            Use(VaultProp(VaultInteractionKind.PatronAltar));
                            ClearDefenders();
                        }
                        Require(Hero.Skills.Count > skills && Hero.Supports.Count > supports, "Living unlocks");
                        Use(VaultProp(VaultInteractionKind.ScavengerAltar));
                        break;
                    case VaultObjectiveKind.GuardianHunt:
                        Use(VaultProp(VaultInteractionKind.DungeonDoor));
                        Use(Chest(VaultChestKind.Ornate));
                        Use(Chest(VaultChestKind.Ornate));
                        Defeat(Monsters.Monsters.Single(m => m.IsBoss));
                        Require(State == GameState.Rift && Hero.DefeatedBosses.Count == 0 &&
                            Hero.Waystones.Count == 0, "independent guardian");
                        break;
                }
                Require(Vault.ObjectiveComplete, "objective " + kind);
                if (kind == VaultObjectiveKind.Monoliths)
                    while (Hero.Inventory.Count < GameLimits.BagSize) Hero.Inventory.Add(items.Generate(1, Rarity.Common));
                if (kind != VaultObjectiveKind.ElixirRush) Use(VaultProp(VaultInteractionKind.ExtractionPortal));
                ShowPanel(PanelId.None);
                Require(UI.Panel == PanelId.VaultSummary && !ContinueSummary() && !Travel(ActId.Sanctuary) &&
                    !Rig.HunterEnabled && Vault.Summary.CrateEarned, "summary lock");
                if (kind == VaultObjectiveKind.Monoliths)
                {
                    ShowTitle(); // Simulate a player process closing at the summary.
                    Require(Continue(2) && UI.Panel == PanelId.VaultSummary, "restore unclaimed crate");
                }
                if (kind == VaultObjectiveKind.Monoliths) Require(Vault.Summary.CrateTier == CompletionCrateTier.Omega, "Omega lines");
                if (kind == VaultObjectiveKind.GuardianHunt) Require(Vault.Summary.CrateTier == CompletionCrateTier.Gilded, "Gilded line");
                if (kind == VaultObjectiveKind.Braziers) Require(Vault.Summary.CrateTier == CompletionCrateTier.Standard, "Standard crate");
                int effectsPlayed = 0;
                void Crate(VaultEffectEvent e) { if (e.Cue == Cue.Crate) effectsPlayed++; }
                Events.Subscribe<VaultEffectEvent>(Crate);
                Require(ClaimCrate() && !ClaimCrate() && effectsPlayed == 1, "single claim");
                Events.Unsubscribe<VaultEffectEvent>(Crate);
                Require(ContinueSummary() && State == GameState.Sanctuary && blessings.DamagePercent == 0, "return");
                if (kind == VaultObjectiveKind.Monoliths)
                {
                    Require(ReturnToTitle() && Continue(2) && Hero.PendingItems.Count == 1 && !ClaimCrate(), "full bag recovery");
                    string reward = Hero.PendingItems.Single().Id;
                    ShowPanel(PanelId.Vendor);
                    Actions.Sell(0);
                    yield return null;
                    Require(Hero.PendingItems.Count == 0 && Hero.Inventory.Count(i => i.Id == reward) == 1, "delivery");
                    Hero.Inventory.Clear();
                    ShowPanel(PanelId.BountyTable);
                    Require(ClaimBounty(bounty) && !ClaimBounty(bounty), "claim bounty once");
                    Require(ReturnToTitle() && Continue(2) && Hero.Bounties[bounty].Claimed, "bounty save");
                }
                yield return null;
            }
            ShowPanel(PanelId.Quests);
            Actions.OpenVault();
            TickVault(901);
            Require(Vault.Summary.TimedOut && !ClaimCrate() && ContinueSummary(), "vault timeout");
            Require(OpenVault(), "death run");
            Combat.TakeDamage(new CombatHitInfo { Faction = Faction.Enemy, Damage = 100000, Flags = HitFlags.DamageOverTime });
            Require(!Vault.Summary.Extracted && !ClaimCrate() && ContinueSummary() && Respawn(), "vault death");
            // Reproduce a pre-vault loadout with no bag or stash slots for a displaced shield.
            var shield = Hero.Equipment[(int)Slot.OffHand];
            Hero.Equipment[(int)Slot.MainHand] = items.Legendary(1, LegendaryPower.MagmaWaveOnSlam);
            while (Hero.Inventory.Count < GameLimits.BagSize) Hero.Inventory.Add(items.Generate(1, Rarity.Common));
            foreach (var tab in Data.Stash.Tabs)
                while (tab.Items.Count < GameLimits.BagSize) tab.Items.Add(items.Generate(1, Rarity.Common));
            Actions.ApplyOptions(new OptionsData { RelaxedVaultTimer = true });
            Require(storage.SaveStash(Data.Stash) && ReturnToTitle() && Continue(2), "load old equipment");
            Require(ItemData.IsEmpty(Hero.Equipment[(int)Slot.OffHand]) && Hero.PendingItems.Single().Id == shield.Id &&
                Data.Options.RelaxedVaultTimer && Hero.VaultRoll == 7, "normalize legacy equipment");
            ShowPanel(PanelId.Vendor);
            Actions.Sell(0);
            yield return null;
            Require(Hero.PendingItems.Count == 0 && Hero.Inventory.Last().Id == shield.Id &&
                !InventoryService.TryEquip(Hero, Hero.Inventory.Count - 1), "no shield with two-handed weapon");
            Require(ReturnToTitle() && Continue(2) && Hero.Inventory.Count(i => i.Id == shield.Id) == 1, "shield persisted once");
            Debug.Log("All five vault objectives, three crate tiers, timer, Hunter, bounties, interrupted claim, full bags and legacy shield recovery verified.");
        }

        void FrameView(Pose pose)
        {
            Rig.Motor.Teleport(pose.position - Data.Camera.transform.localPosition);
            var angles = pose.rotation.eulerAngles;
            Rig.SetLook(angles.y, Mathf.DeltaAngle(0, angles.x));
            Physics.SyncTransforms();
        }

        IEnumerator Showcase(string directory)
        {
            Directory.CreateDirectory(directory);
            Time.captureFramerate = 30;
            var end = new WaitForEndOfFrame();
            yield return null;
            UI.SelectClass(Class.Vanguard);
            yield return end;
            Capture(directory, "01-title-class-select");
            Require(NewGame(0, Class.Vanguard, false, 0), "showcase hero");
            Data.Options.FieldOfView = Data.Camera.fieldOfView = 82;
            Aim(new Vector3(-1.4f, 0, -3.5f), new Vector3(-1.75f, 1.75f, 1));
            yield return null;
            yield return end;
            Capture(directory, "02-emberhold-sanctuary-bounty");

            Require(OpenVault(0, VaultObjectiveKind.GuardianHunt), "showcase vault");
            // Frame the pad and cage together just before the first wave.
            World.Paused = true;
            var common = Layout.Rooms[1].Center;
            Aim(common + new Vector3(0, 0, -13), common + new Vector3(10, 2.15f, -5));
            yield return null;
            yield return end;
            Capture(directory, "03-vault-common-vertical-poi");

            World.Paused = false;
            Aim(common + new Vector3(0, 0, -17), common + Vector3.up * 4);
            Require(Rig.TryHunterPulse(), "hunter sense");
            yield return null;
            yield return end;
            Require(Vault.Beacons.Count > 0, "beacons");
            Capture(directory, "04-vault-hunter-sense-beacons");
            Rig.HunterEnabled = false;
            Rig.HunterEnabled = true;

            var cage = Layout.Spawners.First(s => s.RoomIndex == 1);
            Aim(cage.Position + new Vector3(-1, 0, -4.6f), cage.Position + new Vector3(-2.55f, 1.3f, 0));
            var view = Rig.View;
            view.SampleSwing(0);
            var rest = view.OffHandLocalPos;
            // Advance the real trail along the approach to the held half-swing.
            for (int step = 1; step < 5; step++)
            {
                view.SampleSwing(step * .1f);
                yield return null;
            }
            view.SampleSwing(.5f);
            UI.Notify("Melee swing   t = 0.50     •     Shield at rest");
            yield return null;
            yield return end;
            Require(view.IsOffHandVisible && view.CurrentSwingPhase == .5f && view.OffHandLocalPos == rest, "stable offhand");
            Debug.Log($"Melee t={view.CurrentSwingPhase:F2} shield rest={rest} sampled={view.OffHandLocalPos}");
            Capture(directory, "05-vault-mid-swing-viewmodel");
            view.ReleaseSwingSample();
            UI.Bind(Data, Actions, Events);

            FrameView(World.OmegaShowcase);
            yield return null;
            yield return end;
            Capture(directory, "06-vault-omega-or-challenge-room");

            FrameView(World.BossShowcase);
            var boss = Monsters.Monsters.Single(m => m.IsBoss);
            boss.Engage();
            for (int i = 0; i < 13; i++) yield return null;
            yield return end;
            Require(boss.IsAlive && Data.Target?.Rank == MonsterRank.Boss, "live boss");
            Capture(directory, "07-vault-boss-sanctum-tiers");

            // The seed-zero diagonal visits Omega and Challenge and opens two Ornate chests.
            Use(Chest(VaultChestKind.Ornate));
            Use(Chest(VaultChestKind.Ornate));
            FrameView(World.VaultView(3));
            yield return null;
            yield return end;
            Require(Vault.Bingo.CompletedLines >= 1, "Bingo diagonal");
            UI.Bind(Data, Actions, Events);
            FrameView(World.Showcase);
            UI.OverlayMap = true;
            yield return null;
            yield return end;
            Require(UI.MapProjectionCheck(Screen.width, Screen.height), "map projection");
            Capture(directory, "08-vault-tab-compass-map-1600x900");
            UI.OverlayMap = false;

            ProgressionService.GainXP(Hero, 14500);
            RefreshStats();
            ShowPanel(PanelId.Passives);
            foreach (var id in new[] { 0, 1, 2, 3, 4, 8, 9, 12, 13, 14, 16, 17, 20, 24, 28, 29, 32, 40, 44 })
            {
                Actions.Allocate(id);
                Require(Data.Nodes[id].Allocated, "allocate " + id);
            }
            UI.SelectNode(40);
            yield return null;
            yield return end;
            Require(UI.PassiveLinkBoundsCheck(Screen.width, Screen.height), "passive links");
            Capture(directory, "09-passive-constellation-1600x900");

            ShowPanel(PanelId.None);
            Use(Chest(VaultChestKind.Gilded));
            Use(Chest(VaultChestKind.Gilded));
            Use(VaultProp(VaultInteractionKind.DungeonDoor));
            Use(Chest(VaultChestKind.Altar));
            ClearDefenders();
            FrameView(World.OmegaShowcase);
            UI.Bind(Data, Actions, Events);
            ShowPanel(PanelId.Bingo);
            yield return null;
            yield return end;
            Capture(directory, "10-inventory-or-bingo-card-1600x900");
        }

        static void Capture(string directory, string name)
        {
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), frame.EncodeToPNG());
            Destroy(frame);
            Debug.Log($"Captured {name} at {Screen.width}x{Screen.height}");
        }
    }
}
