using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Presentation;
using Ashenfall.Progression;
using Ashenfall.UI;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        float junkReminder;
        SalvageUndoState lastSalvage;
        CharacterState lastSalvageHero;

        // The workshop raises a static event so both the panel and scripted crafts reach the same cue.
        void OnEnable() => DistrictWorkshop.Crafted += WorkshopCrafted;
        void OnDisable() => DistrictWorkshop.Crafted -= WorkshopCrafted;

        void WorkshopCrafted(CharacterState hero, DistrictRecipe recipe)
        {
            if (hero != null && hero == Hero) PublishHarvestAudio(Cue.WorkshopCraft);
        }

        // Single entry point for Harvest cues. Spatial cues play from the position, others as 2D.
        public void PublishHarvestAudio(Cue cue, Vector3 position = default, bool spatial = false) =>
            Events?.Publish(new HarvestAudioEvent { CueId = (int)cue, Position = position, Spatial = spatial });

        UiActions harvestBound;

        // Idempotent per UiActions instance. New delegates that glue code already assigned are left alone.
        // SalvageJunk and Salvage are wrapped once so Harvest recycling plays its cue and applies the Lens.
        public void BindHarvestSalvageActions(UiActions actions)
        {
            if (actions == null || ReferenceEquals(harvestBound, actions)) return;
            harvestBound = actions;
            var baseSalvage = actions.Salvage;
            actions.SalvageJunk = () => RecycleJunk();
            actions.Salvage = index =>
            {
                if (InHarvest) SalvageGear(index);
                else baseSalvage?.Invoke(index);
            };
            actions.PreviewHarvestBulk ??= PreviewBulkSalvage;
            actions.HarvestBulkSalvage ??= rule => BulkSalvage(rule);
            actions.UndoHarvestSalvage ??= () => UndoLastSalvage();
            actions.SetSalvageSpec ??= spec => SetSalvageSpec(spec);
            actions.HarvestUndoLabel ??= SalvageUndoLabel;
            actions.HarvestSalvageGear ??= index => SalvageGear(index);
        }

        void Start() => BindHarvestSalvageActions(Actions);

        public bool TryCollectJunk(int kind, int count)
        {
            if (!InHarvest || !Playing || !Combat.IsAlive) return false;
            if (!FieldSalvage.Collect(Hero, kind, count, out int scrap, out int dust, out int essence))
            {
                if (Time.unscaledTime >= junkReminder)
                {
                    junkReminder = Time.unscaledTime + 5f;
                    UI.Notify(Hero.SalvageTier == 2 ? "Scrap storage full." : "Junk pocket full • I to salvage");
                }
                return false;
            }
            TrainScavenging();
            RecordFind("junk");
            if (Hero.SalvageTier == 2)
            {
                Feed("Scrap", scrap, Color.yellow);
                if (dust > 0) Feed("Arcane dust", dust, Color.cyan);
                if (essence > 0) Feed("Essence", essence, Color.green);
                if (dust > 0 || essence > 0 || scrap > count) PublishHarvestAudio(Cue.SalvageCrunch);
            }
            else Feed(FieldSalvage.Label(kind), count, Color.gray);
            return true;
        }

        // Recycle the junk pocket. Publishes the crunch cue on success.
        public bool RecycleJunk()
        {
            if (!InHarvest || !At(PanelId.Inventory)) return false;
            FieldSalvage.RecyclePreview(Hero, out int scrap, out int dust, out int essence);
            if (!FieldSalvage.Recycle(Hero))
            {
                UI.Notify("No room for more Scrap.");
                return false;
            }
            PublishHarvestAudio(Cue.SalvageCrunch);
            UI.Notify($"Recovered {scrap} Scrap" + (dust > 0 ? $", {dust} Dust" : "") + (essence > 0 ? $", {essence} Essence." : "."));
            return true;
        }

        // Single-item salvage with the Assayer's Lens bonus layered over the standard yield.
        public bool SalvageGear(int index)
        {
            if (!InHarvest || !At(PanelId.Inventory) || Hero == null || (uint)index >= Hero.Inventory.Count) return false;
            var item = Hero.Inventory[index];
            if (ItemData.IsEmpty(item) || item.Locked)
            {
                UI.Notify("Select unlocked gear to salvage.");
                return false;
            }
            FieldSalvage.LensBonus(Hero, item, out int dust, out int crystals);
            if (!items.Salvage(Hero, index)) return false;
            if (dust > 0 && Hero.ArcaneDust <= int.MaxValue - dust) Hero.ArcaneDust += dust;
            if (crystals > 0 && Hero.VeiledCrystals <= int.MaxValue - crystals) Hero.VeiledCrystals += crystals;
            PublishHarvestAudio(Cue.SalvageCrunch);
            UI.Notify(dust + crystals > 0 ? $"Materials recovered  •  Lens +{dust} Dust, +{crystals} Crystals" : "Materials recovered.");
            return true;
        }

        public SalvagePreview PreviewBulkSalvage(BulkSalvageRule rule) => FieldSalvage.PreviewBulk(Hero, rule);

        public bool BulkSalvage(BulkSalvageRule rule)
        {
            if (!InHarvest || !At(PanelId.Inventory)) return false;
            if (!FieldSalvage.ExecuteBulk(Hero, rule, out var undo))
            {
                UI.Notify("No matching unlocked gear to salvage.");
                return false;
            }
            lastSalvage = undo;
            lastSalvageHero = Hero;
            PublishHarvestAudio(Cue.SalvageCrunch);
            UI.Notify($"Salvaged {undo.Items.Count} items  •  +{undo.ScrapAdded} Scrap, +{undo.DustAdded} Dust, +{undo.CrystalsAdded} Crystals  •  Undo ready");
            return true;
        }

        public bool CanUndoSalvage() =>
            InHarvest && lastSalvage != null && ReferenceEquals(lastSalvageHero, Hero) &&
            FieldSalvage.CanUndo(Hero, lastSalvage);

        public string SalvageUndoLabel()
        {
            if (!CanUndoSalvage()) return null;
            return $"Restores {lastSalvage.Items.Count} items  •  returns {lastSalvage.ScrapAdded} Scrap, " +
                $"{lastSalvage.DustAdded} Dust, {lastSalvage.CrystalsAdded} Crystals";
        }

        public bool UndoLastSalvage()
        {
            if (!InHarvest || !At(PanelId.Inventory)) return false;
            if (!CanUndoSalvage() || !FieldSalvage.TryUndo(Hero, lastSalvage))
            {
                UI.Notify("Cannot undo: free bag space and keep the salvaged materials.");
                return false;
            }
            lastSalvage = null;
            lastSalvageHero = null;
            UI.Notify("Salvage undone  •  gear restored.");
            return true;
        }

        public bool SetSalvageSpec(int spec)
        {
            if (!InHarvest || !At(PanelId.Inventory)) return false;
            if (!FieldSalvage.SetSpecialization(Hero, spec))
            {
                UI.Notify("Upgrade the salvage tool to tier II first.");
                return false;
            }
            UI.Notify($"Salvage tool: {FieldSalvage.SpecName(spec)}");
            return true;
        }
    }
}
