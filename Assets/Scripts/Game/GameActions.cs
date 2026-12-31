using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using Ashenfall.UI;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        static readonly KeyCode[] Shortcuts = { KeyCode.I, KeyCode.K, KeyCode.P, KeyCode.J, KeyCode.B };
        static readonly PanelId[] Panels = { PanelId.Inventory, PanelId.Gems, PanelId.Passives, PanelId.Quests, PanelId.Bingo };

        void Update()
        {
            if (automated || State is GameState.Loading or GameState.Victory or GameState.Dead) return;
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
            for (int i = 0; i < Shortcuts.Length; i++)
                if (Input.GetKeyDown(Shortcuts[i]))
                {
                    Toggle(Panels[i]);
                    return;
                }
            if (!Playing) return;
            // IMGUI activates buttons on press. Don't cast until the click is released.
            if (!Rig.InputEnabled && !Input.GetMouseButton(0) && !Input.GetMouseButton(1))
                Rig.SetInputEnabled(true);
            if (Input.GetKeyDown(KeyCode.Tab)) UI.OverlayMap = !UI.OverlayMap;
            if (Input.GetKeyDown(KeyCode.Z)) CycleFilter();
            if (Input.GetKeyDown(KeyCode.G)) Interact();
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
            if (e.Panel == PanelId.Bingo && !Layout.IsVault) return;
            if ((e.Panel is >= PanelId.Crafting and <= PanelId.Waypoint or PanelId.BountyTable) &&
                Hero.Act != ActId.Sanctuary) return;
            Pause(GameState.Paused, e.Panel);
            if (e.Panel == PanelId.MapDevice && !Hero.Waypoints.Contains(ActId.AstralRift))
                UI.Notify("Defeat Ignaroth in Act III to awaken the device.");
        }

        bool At(PanelId panel) => State == GameState.Paused && UI.Panel == panel && Combat.IsAlive;
        bool AtDevice() => At(PanelId.MapDevice) && Hero.Waypoints.Contains(ActId.AstralRift);

        void Feedback(bool success, string failure, string message = null)
        {
            if (!success) UI.Notify(failure);
            else if (message != null) UI.Notify(message);
        }

        UiActions BindActions() => new()
        {
            Vault = new VaultUiActions
            {
                HunterPulse = () => { if (Rig && Rig.TryHunterPulse()) RefreshHunter(); },
                CycleHunterFilter = () => { if (Rig && Rig.CycleHunterFilter()) RefreshHunter(); },
                ClaimBounty = i => ClaimBounty(i),
                RerollBounty = i => RerollBounty(i),
                ClaimCrate = () => ClaimCrate(),
                ContinueSummary = () => ContinueSummary()
            },
            OpenVault = () =>
            {
                if (At(PanelId.Quests) || At(PanelId.Waypoint) || At(PanelId.BountyTable)) OpenVault();
            },
            PanelRequested = ShowPanel,
            Create = (slot, hero, hardcore, seed) => NewGame(slot, hero, hardcore, seed),
            Load = slot => Feedback(Continue(slot), "Cannot continue this character."),
            Delete = slot => Delete(slot),
            Respawn = () => Respawn(),
            ReturnToTitle = () => ReturnToTitle(),
            ContinueVictory = () => ContinueVictory(),
            Quit = () => Application.Quit(),
            Save = () => { if (Save()) UI.Notify("Journey saved."); },
            ApplyOptions = ApplyOptions,
            Travel = act => Feedback(Travel(act), "Waypoint still locked."),
            Equip = i => Feedback(At(PanelId.Inventory) && InventoryService.TryEquip(Hero, i, Events), "Check the slot. Two-handed weapons need both hands."),
            Unequip = slot => Feedback(At(PanelId.Inventory) && InventoryService.TryUnequip(Hero, slot, Events), "No room in bag."),
            Craft = (i, orb, essence) => Feedback(At(PanelId.Crafting) && items.Craft(Hero, i, orb, essence),
                "That orb cannot modify the selected item.", "Craft complete."),
            Salvage = i => Feedback(At(PanelId.Crafting) && items.Salvage(Hero, i), "Select gear to salvage.", "Materials recovered."),
            Buy = i => Feedback(At(PanelId.Vendor) && InventoryService.Buy(Hero, Data.Stock, i), "Check your gold and bag space."),
            Sell = i => Feedback(At(PanelId.Vendor) && InventoryService.Sell(Hero, i), "Select gear to sell."),
            Gamble = slot => Feedback(At(PanelId.Gambling) && items.Gamble(Hero, slot),
                "Check your gold and bag space.", "New equipment added to bag."),
            Deposit = (tab, i) => Transfer(tab, i, true),
            Withdraw = (tab, i) => Transfer(tab, i, false),
            Socket = Socket,
            Link = (slot, id) => Feedback(ValidSocket(slot) && Hero.Supports.Contains(id) &&
                Hero.SkillBar[(int)slot].TryLink(id), "Select an active skill with a free link."),
            Unlink = (slot, id) => { if (ValidSocket(slot)) Hero.SkillBar[(int)slot].Supports.Remove(id); },
            LearnSkill = id => Feedback(CanBuyGem() && InventoryService.BuyGem(Hero, id), GemHint(), "Skill learned. Click again to socket."),
            LearnSupport = id => Feedback(CanBuyGem() && InventoryService.BuyGem(Hero, id), GemHint(), "Support learned. Click again to link."),
            Allocate = id => { if (At(PanelId.Passives) && PassiveTree.TryAllocate(Hero, id)) RefreshStats(); },
            CraftWaystone = tier => Feedback(AtDevice() && items.CraftWaystone(Hero, tier),
                "Requires Act III victory and crafting materials.", "Waystone crafted."),
            RerollWaystone = i => Feedback(AtDevice() && items.RerollWaystone(Hero, i), "Requires Act III victory and one Chaos Orb."),
            OpenRift = i => Feedback(OpenRift(i), "Defeat Ignaroth and select a waystone.")
        };

        void ApplyOptions(OptionsData options)
        {
            if (options == null) return;
            Data.Options = options;
            Sound.ApplyOptions(options);
            if (Current == null) optionsChanged = true;
            else Current.Options = Rig.Options = options;
        }

        bool CanBuyGem() => At(PanelId.Gems) && Hero.Act == ActId.Sanctuary;
        string GemHint() => CanBuyGem() ? "You need 20 gold." : "Visit Lyra in Emberhold to learn gems.";

        bool ValidSocket(SkillSlot slot) => At(PanelId.Gems) && (uint)slot < GameLimits.SkillSlots;
        void Socket(SkillSlot slot, SkillId id)
        {
            if (!ValidSocket(slot) || !Hero.Skills.Contains(id)) return;
            var link = Hero.SkillBar[(int)slot];
            link.HasSkill = true;
            link.Skill = id;
        }

        void Transfer(int tab, int index, bool deposit)
        {
            if (!At(PanelId.Stash)) return;
            bool changed = deposit ? InventoryService.Deposit(Hero, Data.Stash, tab, index)
                : InventoryService.Withdraw(Hero, Data.Stash, tab, index);
            if (!changed)
            {
                UI.Notify("Check the destination for free space.");
                return;
            }

            // Each file is atomic. Roll back both lists if either write is rejected.
            bool written = storage.SaveStash(Data.Stash);
            if (written && Save()) return;
            if (!written) StorageError();
            var source = deposit ? Hero.Inventory : Data.Stash.Tabs[tab].Items;
            var destination = deposit ? Data.Stash.Tabs[tab].Items : Hero.Inventory;
            source.Insert(index, destination[^1]);
            destination.RemoveAt(destination.Count - 1);
            if (written && !storage.SaveStash(Data.Stash)) StorageError();
        }
    }
}
