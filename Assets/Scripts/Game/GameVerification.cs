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
            Aim(obj.transform.position - Vector3.forward * 2.3f, obj.Kind == WorldObjectKind.Loot ?
                obj.LabelPosition : Vector3.Lerp(obj.transform.position, obj.LabelPosition, .65f));
            Require(World.Focus(Data.Camera.transform) == obj && Interact(), "Interact with " + obj.Prompt);
        }

        void Use(WorldObjectKind kind) => Use(World.Objects.First(obj => obj.Kind == kind && obj.Available));

        IEnumerator Smoke()
        {
            yield return null;
            Require(State == GameState.Title && NewGame(0, "Elara", false, 701), "create");
            Require(State == GameState.Sanctuary && World.Targets.Count == 3, "sanctuary");
            Require(SaveData.CurrentVersion == 2 && InventoryService.Capacity(Hero) == 20, "v2 starter bag");
            var dummy = World.Targets[1];
            Aim(Layout.PlayerSpawn, dummy.Transform.position + Vector3.up);
            Require(Combat.TryCast(SkillSlot.E, Data.Camera.transform.position, Data.Camera.transform.forward) && Combat.ProjectileCount >= 3, "multishot");
            Combat.Tick(.4f);
            Require(dummy.Dps > 0, "training DPS");
            Require(Combat.TryCast(SkillSlot.RMB, Data.Camera.transform.position, Data.Camera.transform.forward) &&
                Combat.Phasing, "RMB Phase Blink");
            Use(World.Objects.First(obj => obj.name == "Lyra"));
            Require(UI.Panel == PanelId.Gems && Combat.Paused && Monsters.Paused && World.Paused, "gemcutter");
            Actions.Vault.EquipAbility(SkillSlot.E, SkillId.ChainLightning, SupportGemId.Chain);
            Require(Hero.SkillBar[3].Supports.Contains(SupportGemId.Chain) && Hero.Gold == 100, "free augment");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Quartermaster"));
            Actions.Buy(Data.Stock.FindIndex(item => item.Rarity == Rarity.Magic));
            Require(Hero.Inventory.Count == 1 && Hero.Gold < 100, "vendor");
            Actions.Sell(0);
            Require(Hero.Inventory.Count == 0, "sell");
            var smokeCommon = items.Generate(1, Rarity.Common);
            var smokeMagic = items.Generate(1, Rarity.Magic);
            var smokeLockedMagic = items.Generate(1, Rarity.Magic);
            var smokeRare = items.Generate(1, Rarity.Rare);
            var smokeLockedLeg = items.Generate(1, Rarity.Legendary);
            Hero.Inventory.AddRange(new[] { smokeCommon, smokeMagic, smokeLockedMagic, smokeRare, smokeLockedLeg });
            Actions.ToggleLock(2);
            Actions.ToggleLock(4);
            Require(smokeLockedMagic.Locked && smokeLockedLeg.Locked, "toggle lock");
            int goldBeforeLocked = Hero.Gold;
            Actions.Sell(2);
            Require(Hero.Gold == goldBeforeLocked && Hero.Inventory.Count == 5, "locked sell rejected");
            Actions.SellBulk(Rarity.Magic);
            Require(Hero.Inventory.Count == 3 && Hero.Inventory.Contains(smokeLockedMagic) &&
                Hero.Inventory.Contains(smokeRare) && Hero.Inventory.Contains(smokeLockedLeg), "sell bulk magic");
            Actions.SellBulk(Rarity.Mythic);
            Require(Hero.Inventory.Count == 2 && Hero.Inventory.Contains(smokeLockedMagic) &&
                Hero.Inventory.Contains(smokeLockedLeg), "sell bulk mythic skips locked");
            Actions.ToggleLock(0);
            Actions.ToggleLock(1);
            Actions.SellBulk(Rarity.Mythic);
            Require(Hero.Inventory.Count == 0, "sell cleanup");
            ShowPanel(PanelId.None);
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
            var bromCommon = items.Generate(1, Rarity.Common);
            var bromRare = items.Generate(1, Rarity.Rare);
            var bromLockedRare = items.Generate(1, Rarity.Rare);
            var bromLockedLeg = items.Generate(1, Rarity.Legendary);
            Hero.Inventory.AddRange(new[] { bromCommon, bromRare, bromLockedRare, bromLockedLeg });
            Actions.ToggleLock(2);
            Actions.ToggleLock(3);
            int scrapBeforeLocked = Hero.Scrap;
            Actions.Salvage(2);
            Require(Hero.Inventory.Count == 4 && Hero.Scrap == scrapBeforeLocked, "locked salvage rejected");
            Actions.SalvageBulk(Rarity.Rare);
            Require(Hero.Inventory.Count == 2 && Hero.Inventory.Contains(bromLockedRare) &&
                Hero.Inventory.Contains(bromLockedLeg) && Hero.Scrap > scrapBeforeLocked, "salvage bulk rare skips locked");
            Actions.ToggleLock(0);
            Actions.ToggleLock(1);
            Actions.SalvageBulk(Rarity.Mythic);
            Require(Hero.Inventory.Count == 0, "salvage cleanup");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Quartermaster"));
            Actions.Buy(Data.Stock.FindIndex(item => item.Slot == Slot.Bag));
            Require(Hero.Inventory.Count == 1 && Hero.Inventory[0].Slot == Slot.Bag, "buy bag");
            ShowPanel(PanelId.Inventory);
            Actions.Equip(0);
            Require(InventoryService.Capacity(Hero) > 20, "equip bag");
            Require(InventoryService.TryAdd(Hero, items.Generate(1, Rarity.Common, Slot.Magnet)), "receive magnet");
            Actions.Equip(0);
            Require(Data.Stats.PickupRadius > 0, "equip magnet");
            ShowPanel(PanelId.None);
            Use(WorldObjectKind.MapDevice);
            Actions.Vault.SelectCrystal((int)VaultTheme.FrostspireCaverns, (int)VaultObjectiveKind.Monoliths);
            ShowPanel(PanelId.None);
            Require(ReturnToTitle() && Continue(0) && Current.Seed == 701 &&
                Hero.SkillBar[3].Skill == SkillId.ChainLightning && !Travel(ActId.SunkenCatacombs), "continue");
            Use(WorldObjectKind.Waypoint);
            Require(Layout.IsVault && Layout.Theme == VaultTheme.FrostspireCaverns &&
                Layout.Objective == VaultObjectiveKind.Monoliths, "portal selection");
            Use(Chest(VaultChestKind.Wooden));
            var loot = World.Loot.Single();
            loot.Land();
            Use(loot.Interaction);
            Use(VaultProp(VaultInteractionKind.ExtractionPortal));
            Require(Vault.Summary.Kills == 0 && Vault.Summary.ExtractionBonusXp == 14 &&
                Hero.Experience == 42 && ContinueSummary(), "zero kill extraction");
            Use(WorldObjectKind.Stash);
            var id = Hero.Inventory[0].Id;
            Actions.Deposit(2, 0);
            ShowPanel(PanelId.None);
            FatalBlow();
            Require(Respawn() && Combat.IsAlive && ReturnToTitle(), "normal respawn");
            Require(NewGame(1, "Rowan", true, 19), "hardcore");
            Use(WorldObjectKind.Stash);
            Actions.Withdraw(2, 0);
            Require(Hero.Inventory.Single().Id == id, "shared stash");
            ShowPanel(PanelId.None);
            FatalBlow();
            Require(!Respawn() && ReturnToTitle() && !Continue(1) && Data.Saves[1].Character.IsDead, "memorial");
            yield return null;
            Require(FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1 &&
                FindObjectsByType<WorldRuntime>(FindObjectsSortMode.None).Length == 1, "session teardown");
            Debug.Log("Crystal selection, direct portal, plunder, haul bonus, stash and memorial verified.");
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

        WorldObject VaultProp(VaultInteractionKind kind) =>
            World.Objects.First(obj => obj.Available && obj.VaultKind == kind);

        WorldObject Chest(VaultChestKind kind) => World.Objects.First(obj => obj.Available &&
            obj.VaultKind == VaultInteractionKind.Chest && Layout.Chests[obj.VaultIndex].Kind == kind);

        void ClearDefenders()
        {
            foreach (var mob in Monsters.Monsters.Where(m => !m.IsBoss && m.IsAlive && !Layout.Spawns.Contains(m.Data)).ToArray()) Defeat(mob);
        }

        IEnumerable VerifyVaults()
        {
            Require(NewGame(2, "Corvin", false, 0), "vault hero");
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
                Require(OpenVault(5229, kind) && Layout.IsVault && Monsters.Level == level && !Travel(ActId.Sanctuary),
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
                        World.TickVault(8.1f);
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
                        Hero.FlaskCharges[0] = 1;
                        for (int i = 0; i < 2; ++i)
                        {
                            Use(Chest(VaultChestKind.Ornate));
                            Use(Chest(VaultChestKind.Gilded));
                            Use(Chest(VaultChestKind.Living));
                            Use(VaultProp(VaultInteractionKind.VaultOre));
                        }
                        Require(Hero.FlaskCharges[0] == 3, "Living potion");
                        Use(VaultProp(VaultInteractionKind.ScavengerAltar));
                        break;
                    case VaultObjectiveKind.GuardianHunt:
                        Use(VaultProp(VaultInteractionKind.DungeonDoor));
                        Use(Chest(VaultChestKind.Ornate));
                        Use(Chest(VaultChestKind.Ornate));
                        int drops = World.Loot.Count;
                        Defeat(Monsters.Monsters.Single(m => m.IsBoss));
                        Require(World.Loot.Count == drops && World.Objects.Count(o => o.Available &&
                            o.VaultKind == VaultInteractionKind.Chest && Layout.Chests[o.VaultIndex].GuardianLocked) == 3,
                            "Guardian hoard");
                        Require(State == GameState.Rift && Hero.DefeatedBosses.Count == 0 &&
                            Hero.Waystones.Count == 0, "independent guardian");
                        break;
                }
                Require(Vault.ObjectiveComplete, "objective " + kind);
                if (kind == VaultObjectiveKind.Monoliths)
                    while (Hero.Inventory.Count < InventoryService.Capacity(Hero)) Hero.Inventory.Add(items.Generate(1, Rarity.Common));
                if (kind != VaultObjectiveKind.ElixirRush) Use(VaultProp(VaultInteractionKind.ExtractionPortal));
                Require(Vault.Summary.ExtractionBonusXp == Vault.Summary.Experience / 2, "haul bonus");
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
            // Exercise a conflicting loadout with no bag or stash slots for a displaced shield.
            var shield = Hero.Equipment[(int)Slot.OffHand];
            Hero.Equipment[(int)Slot.MainHand] = items.Legendary(1, LegendaryPower.MagmaWaveOnSlam);
            while (Hero.Inventory.Count < InventoryService.Capacity(Hero)) Hero.Inventory.Add(items.Generate(1, Rarity.Common));
            foreach (var tab in Data.Stash.Tabs)
                while (tab.Items.Count < GameLimits.BagSize) tab.Items.Add(items.Generate(1, Rarity.Common));
            Actions.ApplyOptions(new OptionsData { RelaxedVaultTimer = true });
            Require(storage.SaveStash(Data.Stash) && ReturnToTitle() && Continue(2), "load conflicting equipment");
            Require(ItemData.IsEmpty(Hero.Equipment[(int)Slot.OffHand]) && Hero.PendingItems.Single().Id == shield.Id &&
                Data.Options.RelaxedVaultTimer && Hero.VaultRoll == 7, "reserve displaced shield");
            ShowPanel(PanelId.Vendor);
            Actions.Sell(0);
            yield return null;
            Require(Hero.PendingItems.Count == 0 && Hero.Inventory.Last().Id == shield.Id &&
                !InventoryService.TryEquip(Hero, Hero.Inventory.Count - 1), "no shield with two-handed weapon");
            Require(ReturnToTitle() && Continue(2) && Hero.Inventory.Count(i => i.Id == shield.Id) == 1, "shield persisted once");
            Debug.Log("All five vault objectives, three crate tiers, timer, Hunter, bounties, interrupted claim, full bags and displaced shield recovery verified.");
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
            UI.SelectSlot(0, "Wayfarer");
            yield return end;
            Capture(directory, "01-title-class-select");
            Require(NewGame(0, "Wayfarer", false, 0), "showcase hero");
            Data.Options.FieldOfView = Data.Camera.fieldOfView = 82;
            Aim(new Vector3(-1.4f, 0, -6), new Vector3(.3f, 2, 5));
            yield return null;
            yield return end;
            Capture(directory, "02-emberhold-vault-hub");

            Require(OpenVault(0, VaultObjectiveKind.Monoliths, VaultTheme.VerdantOvergrowth), "village vault");
            World.Paused = true;
            Monsters.AutoTick = false;
            FrameView(World.VaultView(Layout.Rooms.FindIndex(r => r.Template == VaultRoomTemplate.CentralSpire)));
            yield return null;
            yield return end;
            Capture(directory, "03-open-valley-village-vista");

            Use(VaultProp(VaultInteractionKind.ExtractionPortal));
            Require(ContinueSummary() && OpenVault(0, VaultObjectiveKind.GuardianHunt, VaultTheme.CinderforgeFoundry),
                "second biome");
            World.Paused = true;
            Monsters.AutoTick = false;
            var interior = World.VaultInteriorView(Layout.Rooms.FindIndex(r => r.Tier == VaultRoomTier.Challenge));
            Require(Physics.Raycast(interior.position, Vector3.up, 8f, ~0, QueryTriggerInteraction.Ignore), "interior ceiling");
            FrameView(interior);
            yield return null;
            yield return end;
            Capture(directory, "04-enclosed-crypt-or-interior-room");

            World.Paused = false;
            Require(InventoryService.TryAdd(Hero, items.Generate(35, Rarity.Common, Slot.Magnet)) &&
                InventoryService.TryEquip(Hero, Hero.Inventory.Count - 1, Events), "showcase magnet");
            var cluster = Layout.Pois[0].Position;
            Aim(cluster + Vector3.back * 2.65f, cluster + Vector3.up);
            var view = Rig.View;
            view.SampleSwing(0);
            var rest = view.OffHandLocalPos;
            Require(CastPrimary() && World.Loot.Count >= 2 && Vault.PlunderFeed.Count >= 2, "cluster cleave");
            for (int step = 1; step <= 5; step++)
            {
                view.SampleSwing(step * .1f);
                yield return null;
            }
            yield return end;
            Require(view.IsOffHandVisible && view.CurrentSwingPhase == .5f && view.OffHandLocalPos == rest, "stable offhand");
            Require(World.GetComponentsInChildren<Transform>().Count(t => t.name == "PlunderToken" &&
                t.position.y > cluster.y + 1) >= 2, "airborne treasure");
            Debug.Log($"Melee t={view.CurrentSwingPhase:F2} shield rest={rest} sampled={view.OffHandLocalPos}");
            Capture(directory, "05-vault-chest-smash-magnet-looting");
            view.ReleaseSwingSample();

            for (int i = 0; i < 24; i++) yield return null;
            Require(Hero.Inventory.Count >= 2, "magnet");
            var feet = Layout.PlayerSpawn;
            Aim(feet, feet + Vector3.forward * 2 + Vector3.up * 1.5f);
            var brute = Monsters.Spawn(new MonsterSpawnData
            {
                Archetype = MonsterArchetype.Brute, Position = feet + Vector3.forward * 1.9f + Vector3.right * .45f
            });
            Physics.SyncTransforms();
            float before = Hero.Life;
            for (int i = 0; i < 200 && Hero.Life == before; i++) Monsters.Step(.01f);
            Require(brute.IsAlive && Hero.Life < before && UI.HurtFlashAlpha > .35f, "live guard strike");
            yield return null;
            yield return end;
            Capture(directory, "06-vault-damage-taken-crimson-vignette");

            ShowPanel(PanelId.Gems);
            yield return null;
            yield return end;
            Capture(directory, "08-vault-abilities-streamlined-ui");
            ShowPanel(PanelId.None);
            UI.OverlayMap = true;
            yield return null;
            yield return end;
            Require(UI.MapProjectionCheck(Screen.width, Screen.height), "map projection");
            Capture(directory, "09-vault-tab-compass-map-1600x900");
            UI.OverlayMap = false;

            ProgressionService.GainXP(Hero, Enumerable.Range(Hero.Level, 20).Sum(ProgressionService.RequiredXP));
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
            Capture(directory, "10-passive-constellation-1600x900");
            ShowPanel(PanelId.None);

            Use(VaultProp(VaultInteractionKind.ExtractionPortal));
            Require(ContinueSummary() && State == GameState.Sanctuary, "return to emberhold for store");
            Hero.Inventory.Clear();
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Common, Slot.Gloves));
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Common, Slot.Boots));
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Magic, Slot.Helm));
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Magic, Slot.Bag));
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Rare, Slot.Magnet));
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Rare, Slot.Amulet));
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Legendary, Slot.Chest));
            Hero.Inventory.Add(items.Generate(Hero.Level, Rarity.Legendary, Slot.MainHand));
            Hero.Inventory.Add(items.SetPiece(Hero.Level, 0, Slot.Helm));
            Hero.Inventory.Add(items.Legendary(Hero.Level, LegendaryPower.ChainLightningOnCrit, mythic: true));
            Use(World.Objects.First(obj => obj.name == "Quartermaster"));
            Require(UI.Panel == PanelId.Vendor, "quartermaster panel");
            Actions.ToggleLock(4);
            Actions.ToggleLock(6);
            Require(Hero.Inventory[4].Locked && Hero.Inventory[6].Locked, "showcase locked gear");
            UI.SelectItem(4);
            yield return null;
            yield return end;
            Capture(directory, "07-quartermaster-sell-all-locked-gear");
        }

        static void Capture(string directory, string name)
        {
            Require(Screen.width == 1600 && Screen.height == 900, "showcase dimensions");
            var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), frame.EncodeToPNG());
            Destroy(frame);
            Debug.Log($"Captured {name} at {Screen.width}x{Screen.height}");
        }
    }
}
