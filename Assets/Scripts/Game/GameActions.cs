using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using Ashenfall.UI;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        static readonly (BindAction action, PanelId panel)[] Shortcuts =
        {
            (BindAction.Inventory, PanelId.Inventory),
            (BindAction.Abilities, PanelId.Gems),
            (BindAction.Character, PanelId.Passives),
            (BindAction.Workshop, PanelId.Quests),
            (BindAction.Journal, PanelId.Bingo)
        };

        void Update()
        {
            if (automated || State is GameState.Loading or GameState.Victory or GameState.Dead) return;
            if (UI.IsRebinding) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ShowPanel(UI.Panel == PanelId.None && Playing ? PanelId.Pause : PanelId.None);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F1))
            {
                Toggle(PanelId.Options);
                return;
            }
            if (State == GameState.Title) return;
            var opts = Data.Options ?? new OptionsData();
            for (int i = 0; i < Shortcuts.Length; i++)
                if (Input.GetKeyDown(opts.GetKey(Shortcuts[i].action)))
                {
                    var panel = Shortcuts[i].panel;
                    Toggle(panel != PanelId.Quests ? panel : InHarvest ? PanelId.Crafting :
                        Layout.IsVault ? PanelId.Bingo : PanelId.Quests);
                    return;
                }
            if (!Playing) return;
            // IMGUI activates buttons on press. Don't cast until the click is released.
            if (!Rig.InputEnabled && !Input.GetMouseButton(0) && !Input.GetMouseButton(1))
                Rig.SetInputEnabled(true);
            if (InHarvest && Input.GetKeyDown(opts.GetKey(BindAction.Tonic))) DrinkRemedy(true);
            if (InHarvest && Input.GetKeyDown(opts.GetKey(BindAction.Elixir))) DrinkRemedy(false);
            if (Input.GetKeyDown(opts.GetKey(BindAction.Map))) UI.OverlayMap = !UI.OverlayMap;
            if (Input.GetKeyDown(opts.GetKey(BindAction.LootFilter))) CycleFilter();
            if (Input.GetKeyDown(opts.GetKey(BindAction.Interact))) Interact();
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !automated && Playing) ShowPanel(PanelId.Pause);
        }

        public bool Interact()
        {
            if (!Playing || !Combat.IsAlive) return false;
            var target = World.Focus(Data.Camera.transform);
            if (!target) return false;
            target.Interact(Rig.gameObject);
            return true;
        }

        public void CycleFilter()
        {
            if (!Playing) return;
            Hero.LootFilter = World.CycleFilter();
            UI.Notify("Loot filter  •  " + Hero.LootFilter);
        }

        void Toggle(PanelId panel) => ShowPanel(UI.Panel == panel ? PanelId.None : panel);

        public void ShowPanel(PanelId panel) => Events.Publish(new PanelRequestedEvent { Panel = panel });

        void PanelRequested(PanelRequestedEvent e)
        {
            if ((uint)e.Panel > (uint)PanelId.BountyTable || UI.Panel == PanelId.VaultSummary) return;
            if (State == GameState.Title)
            {
                if (e.Panel is PanelId.Options or PanelId.Controls or PanelId.None) UI.Show(e.Panel);
                return;
            }
            if (!Playing && State != GameState.Paused) return;
            if (e.Panel == PanelId.None)
            {
                if (!Playing) Resume();
                return;
            }
            if (InHarvest && (e.Panel is PanelId.Vendor or PanelId.Gambling || (Data.Away && e.Panel == PanelId.Stash))) return;
            if (e.Panel == PanelId.Bingo && !Layout.IsVault && !InHarvest) return;
            if (InHarvest && e.Panel is PanelId.Quests or PanelId.Waypoint or PanelId.MapDevice or PanelId.BountyTable) return;
            if ((e.Panel is >= PanelId.Crafting and <= PanelId.Waypoint or PanelId.BountyTable) &&
                Hero.Act != ActId.Sanctuary) return;
            Pause(GameState.Paused, e.Panel == PanelId.Quests && Layout.IsVault ? PanelId.Bingo : e.Panel);
        }

        bool At(PanelId panel) => State == GameState.Paused && UI.Panel == panel && Combat.IsAlive;
        bool AtAltar => At(PanelId.Quests) || At(PanelId.Waypoint) || At(PanelId.MapDevice);

        void Feedback(bool success, string failure, string message = null)
        {
            if (!success) UI.Notify(failure);
            else if (message != null) UI.Notify(message);
        }

        UiActions BindActions()
        {
            UiActions actions = new()
        {
            Vault = new VaultUiActions
            {
                EquipAbility = (slot, skill, augment) =>
                {
                    if (At(PanelId.Gems)) VaultAbilityCatalog.TryEquip(Hero, slot, skill, augment);
                },
                SelectCrystal = (theme, objective) =>
                {
                    if (!AtAltar || theme < -1 || theme > (int)VaultTheme.AstralCitadel ||
                        objective < -1 || objective > (int)VaultObjectiveKind.GuardianHunt) return;
                    Hero.SelectedVaultTheme = theme;
                    Hero.SelectedVaultObjective = objective;
                },
                HunterPulse = () => { if (Rig && Rig.TryHunterPulse()) RefreshHunter(); },
                CycleHunterFilter = () => { if (Rig && Rig.CycleHunterFilter()) RefreshHunter(); },
                ClaimBounty = i => ClaimBounty(i),
                RerollBounty = i => RerollBounty(i),
                ClaimCrate = () => ClaimCrate(),
                ContinueSummary = () => ContinueSummary()
            },
            OpenVault = () =>
            {
                if (AtAltar || At(PanelId.BountyTable)) OpenVault();
            },
            PanelRequested = ShowPanel,
            Create = (slot, name, hardcore, seed) => NewGame(slot, name, hardcore, seed),
            Load = slot => Feedback(Continue(slot), "Cannot continue this character."),
            Delete = slot => Delete(slot),
            Respawn = () => Respawn(),
            ReturnToTitle = () => ReturnToTitle(),
            Quit = () => Application.Quit(),
            Save = () => { if (Data.Away) UI.Notify("Return to market to save your haul."); else if (Save()) UI.Notify("Journey saved."); },
            ApplyOptions = ApplyOptions,
            Travel = act => Travel(act),
            SalvageJunk = () =>
            {
                if (!InHarvest || !At(PanelId.Inventory)) return;
                int count = Hero.JunkCount;
                Feedback(FieldSalvage.Recycle(Hero), "No room for more Scrap.", $"Recovered {count} Scrap.");
            },
            UpgradeSalvageTool = () =>
            {
                if (!InHarvest || !At(PanelId.Inventory)) return;
                Feedback(FieldSalvage.Upgrade(Hero), "Cannot upgrade this tool.", "Salvage tool upgraded.");
            },
            Equip = i => Feedback(At(PanelId.Inventory) && InventoryService.TryEquip(Hero, i, Events), "Check bag capacity and equipment slots. Two-handed weapons need both hands."),
            Unequip = slot => Feedback(At(PanelId.Inventory) && InventoryService.TryUnequip(Hero, slot, Events), "Unequipping this item would exceed bag capacity."),
            ImproveAttribute = ImproveAttribute,
            MakeRecipe = MakeRecipe,
            DrinkRemedy = DrinkRemedy,
            Craft = (i, orb, essence) => Feedback(!InHarvest && At(PanelId.Crafting) && items.Craft(Hero, i, orb, essence),
                "That orb cannot modify the selected item.", "Craft complete."),
            Salvage = i => Feedback((InHarvest ? At(PanelId.Inventory) : At(PanelId.Crafting)) && items.Salvage(Hero, i), "Select gear to salvage.", "Materials recovered."),
            SalvageBulk = maxRarity =>
            {
                if (InHarvest || !At(PanelId.Crafting)) return;
                var (count, scrap, dust, crystals) = items.SalvageBulk(Hero, maxRarity);
                UI.Notify(count > 0
                    ? $"Salvaged {count} items  •  +{scrap} Scrap, +{dust} Dust, +{crystals} Crystals"
                    : "No matching unlocked gear to salvage.");
            },
            Buy = i => Feedback(At(PanelId.Vendor) && InventoryService.Buy(Hero, Data.Stock, i), "Check your gold and bag space."),
            Sell = i =>
            {
                bool locked = At(PanelId.Vendor) && (uint)i < Hero.Inventory.Count &&
                    !ItemData.IsEmpty(Hero.Inventory[i]) && Hero.Inventory[i].Locked;
                Feedback(At(PanelId.Vendor) && InventoryService.Sell(Hero, i),
                    locked ? "Item is locked. Unlock it first." : "Select gear to sell.");
            },
            SellBulk = maxRarity =>
            {
                if (!At(PanelId.Vendor)) return;
                var (count, gold) = InventoryService.SellBulk(Hero, maxRarity);
                UI.Notify(count > 0 ? $"Sold {count} items  •  +{gold} gold" : "No matching unlocked gear to sell.");
            },
            ToggleLock = i =>
            {
                if (State != GameState.Paused || !Combat.IsAlive ||
                    UI.Panel is not (PanelId.Inventory or PanelId.Vendor or PanelId.Crafting or PanelId.Stash)) return;
                if (InventoryService.ToggleLock(Hero, i))
                {
                    var item = Hero.Inventory[i];
                    UI.Notify((item.Locked ? "Locked  •  " : "Unlocked  •  ") + item.Name);
                }
            },
            Gamble = slot => Feedback(At(PanelId.Gambling) && items.Gamble(Hero, slot),
                "Check your gold and bag space.", "New equipment added to bag."),
            Deposit = (tab, i) => Transfer(tab, i, true),
            Withdraw = (tab, i) => Transfer(tab, i, false),
            Allocate = id => { if (!InHarvest && At(PanelId.Passives) && PassiveTree.TryAllocate(Hero, id)) RefreshStats(); },
            };
            BindHarvestSalvageActions(actions);
            return actions;
        }

        void ApplyOptions(OptionsData options)
        {
            if (options == null) return;
            Data.Options = options;
            Sound.ApplyOptions(options);
            if (!Application.isBatchMode &&
                (Screen.width != options.EffectiveWidth || Screen.height != options.EffectiveHeight ||
                 Screen.fullScreen != options.Fullscreen))
            {
                Screen.SetResolution(options.EffectiveWidth, options.EffectiveHeight, options.Fullscreen);
            }
            if (Current == null) optionsChanged = true;
            else Current.Options = Rig.Options = options;
        }

        void RestoreKit()
        {
            // Refresh weapon and potion slots, then restore valid ability choices.
            var saved = (GemLinkState[])Hero.SkillBar.Clone();
            VaultAbilityCatalog.ApplyDefaults(Hero);
            foreach (var slot in new[] { SkillSlot.RMB, SkillSlot.Q, SkillSlot.E, SkillSlot.F })
            {
                var link = saved[(int)slot];
                if (link.HasSkill && link.Supports.Count == 1)
                    VaultAbilityCatalog.TryEquip(Hero, slot, link.Skill, link.Supports[0]);
            }
            if (Hero.SelectedVaultTheme is < -1 or > (int)VaultTheme.AstralCitadel) Hero.SelectedVaultTheme = -1;
            if (Hero.SelectedVaultObjective is < -1 or > (int)VaultObjectiveKind.GuardianHunt) Hero.SelectedVaultObjective = -1;
        }

        void Transfer(int tab, int index, bool deposit)
        {
            if (!At(PanelId.Stash) || InHarvest &&
                (Data.Away || departure != null || !InMarket(Rig.transform.position) || Data.Journal?.Banked == true)) return;
            string previous = JsonUtility.ToJson(Data.Stash);
            bool changed = deposit ? InventoryService.Deposit(Hero, Data.Stash, tab, index)
                : InventoryService.Withdraw(Hero, Data.Stash, tab, index);
            if (!changed)
            {
                UI.Notify("Check the destination for free space.");
                return;
            }

            if (storage.SaveTransfer(Current, Data.Stash, previous))
            {
                if (storage.LastError != null) UI.Notify("Transfer saved. Final files will retry on next save.");
                return;
            }
            StorageError();
            var source = deposit ? Hero.Inventory : Data.Stash.Tabs[tab].Items;
            var destination = deposit ? Data.Stash.Tabs[tab].Items : Hero.Inventory;
            source.Insert(index, destination[^1]);
            destination.RemoveAt(destination.Count - 1);
        }
    }
}
