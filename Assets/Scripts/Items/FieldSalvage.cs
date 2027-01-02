using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Ashenfall.Core;

namespace Ashenfall.Items
{
    // Bulk salvage rules offered by the Harvest inventory. Locked and empty items never match.
    public enum BulkSalvageRule { CommonOnly, CommonAndMagic, BelowLevelMinus3 }

    public sealed class SalvagePreview
    {
        public int Count, Scrap, Dust, Crystals;
        public List<ItemData> Matches = new();
    }

    // Everything needed to exactly reverse one bulk salvage.
    public sealed class SalvageUndoState
    {
        public List<ItemData> Items = new();
        public int ScrapAdded, DustAdded, CrystalsAdded;
    }

    public static class FieldSalvage
    {
        // Tier-2 specializations. 0 means none chosen yet (plain auto-scrap).
        public const int Compactor = 1, Aludel = 2, Lens = 3;

        sealed class Progress { public int Pickups, Glass, Cloth; }
        static readonly ConditionalWeakTable<CharacterState, Progress> progress = new();
        static Progress Track(CharacterState h) => progress.GetOrCreateValue(h);

        public static string Label(int kind) => kind switch
        {
            0 => "Bent nails", 1 => "Torn cloth", 2 => "Broken glass", _ => ""
        };

        public static string SpecName(int spec) => spec switch
        {
            Compactor => "Field Compactor", Aludel => "Alchemist's Aludel", Lens => "Assayer's Lens", _ => "Unspecialized"
        };

        public static string SpecShort(int spec) => spec switch
        {
            Compactor => "Compactor", Aludel => "Aludel", Lens => "Lens", _ => "None"
        };

        public static string SpecEffect(int spec) => spec switch
        {
            Compactor => "Junk becomes Scrap on pickup, +1 Scrap every 4th pickup.",
            Aludel => "Junk also distills +1 Dust per 3 glass and +1 Essence per 5 cloth.",
            Lens => "Magic+ gear: +50% Dust. Rares: 35% bonus Crystal. +1 Scrap per smash.",
            _ => "Choose a specialization for the tool."
        };

        public static int UpgradeCost(int tier) => tier switch { 0 => 20, 1 => 60, _ => 0 };

        static bool Active(CharacterState h, int spec) => h != null && h.SalvageTier == 2 && h.SalvageSpec == spec;

        // Progress toward the next periodic bonus, for display.
        public static int CompactorProgress(CharacterState h) => h == null ? 0 : Track(h).Pickups % 4;
        public static void AludelProgress(CharacterState h, out int glass, out int cloth)
        {
            var p = h == null ? new Progress() : Track(h);
            glass = p.Glass; cloth = p.Cloth;
        }

        public static bool SetSpecialization(CharacterState h, int spec)
        {
            if (h == null || h.SalvageTier != 2 || spec < Compactor || spec > Lens) return false;
            h.SalvageSpec = spec;
            return true;
        }

        // Extra Scrap for breaking a container with the Assayer's Lens.
        public static int SmashBonusScrap(CharacterState h) => Active(h, Lens) ? 1 : 0;

        static bool Fits(int current, long add) => add >= 0 && current <= int.MaxValue - add;

        // A pile is atomic. Failed pickups remain on the ground for another pass.
        public static bool Collect(CharacterState h, int kind, int count) =>
            Collect(h, kind, count, out _, out _, out _);

        // Reports what the pile yielded when the tool converts it directly.
        public static bool Collect(CharacterState h, int kind, int count, out int scrap, out int dust, out int essence)
        {
            scrap = dust = essence = 0;
            if ((uint)kind > 2 || count <= 0) return false;
            if (h.SalvageTier == 2)
            {
                var p = Track(h);
                scrap = count;
                int pickups = p.Pickups, glass = p.Glass, cloth = p.Cloth;
                if (h.SalvageSpec == Compactor && ++pickups % 4 == 0) scrap++;
                if (h.SalvageSpec == Aludel)
                {
                    if (kind == 2) { glass += count; dust = glass / 3; glass %= 3; }
                    if (kind == 1) { cloth += count; essence = cloth / 5; cloth %= 5; }
                }
                int essenceHeld = h.Currency[(int)CurrencyOrbId.Essence];
                if (!Fits(h.Scrap, scrap) || !Fits(h.ArcaneDust, dust) || !Fits(essenceHeld, essence))
                {
                    scrap = dust = essence = 0;
                    return false;
                }
                h.Scrap += scrap;
                h.ArcaneDust += dust;
                h.Currency[(int)CurrencyOrbId.Essence] += essence;
                p.Pickups = pickups; p.Glass = glass; p.Cloth = cloth;
                return true;
            }
            if (count > h.BagCapacity() - h.JunkCount) return false;
            switch (kind)
            {
                case 0: h.BentNails += count; break;
                case 1: h.TornCloth += count; break;
                case 2: h.BrokenGlass += count; break;
            }
            return true;
        }

        public static void RecyclePreview(CharacterState h, out int scrap, out int dust, out int essence)
        {
            scrap = h == null ? 0 : h.JunkCount;
            dust = essence = 0;
            if (!Active(h, Aludel)) return;
            dust = h.BrokenGlass / 3;
            essence = h.TornCloth / 5;
        }

        public static bool Recycle(CharacterState h)
        {
            RecyclePreview(h, out int count, out int dust, out int essence);
            if (count <= 0 || !Fits(h.Scrap, count) || !Fits(h.ArcaneDust, dust) ||
                !Fits(h.Currency[(int)CurrencyOrbId.Essence], essence)) return false;
            h.Scrap += count;
            h.ArcaneDust += dust;
            h.Currency[(int)CurrencyOrbId.Essence] += essence;
            h.BentNails = h.TornCloth = h.BrokenGlass = 0;
            return true;
        }

        public static bool Upgrade(CharacterState h)
        {
            int cost = UpgradeCost(h.SalvageTier);
            if (cost <= 0 || h.Scrap < cost) return false;
            h.Scrap -= cost;
            h.SalvageTier++;
            if (h.SalvageTier == 2)
            {
                if (h.SalvageSpec < Compactor || h.SalvageSpec > Lens) h.SalvageSpec = Compactor;
                Recycle(h);
            }
            return true;
        }

        // --- Gear salvage -------------------------------------------------------------

        static uint Hash(string id)
        {
            uint hash = 2166136261;
            foreach (char c in id ?? "") hash = (hash ^ c) * 16777619;
            return hash;
        }

        // Stable per item, so previews always match the eventual payout.
        static float Roll(ItemData item) => (Hash(item.Id) >> 8) / (float)(1 << 24);

        public static void GearYield(CharacterState h, ItemData item, out int scrap, out int dust, out int crystals)
        {
            int quality = (int)item.Rarity;
            scrap = 1 + item.Level / 5 + quality;
            dust = quality;
            crystals = Math.Max(0, quality - 1);
            if (!Active(h, Lens)) return;
            if (quality >= (int)Rarity.Magic) dust += Math.Max(1, dust / 2);
            if (quality >= (int)Rarity.Rare && Roll(item) < .35f) crystals++;
        }

        // Only the Lens' additions, for the single-item salvage that already pays the base yield.
        public static void LensBonus(CharacterState h, ItemData item, out int dust, out int crystals)
        {
            GearYield(h, item, out _, out int d, out int c);
            int quality = (int)item.Rarity;
            dust = d - quality;
            crystals = c - Math.Max(0, quality - 1);
        }

        static bool Matches(CharacterState h, ItemData item, BulkSalvageRule rule)
        {
            if (ItemData.IsEmpty(item) || item.Locked) return false;
            return rule switch
            {
                BulkSalvageRule.CommonOnly => item.Rarity == Rarity.Common,
                BulkSalvageRule.CommonAndMagic => item.Rarity <= Rarity.Magic,
                // Never sweep up Legendary and better just for being old.
                BulkSalvageRule.BelowLevelMinus3 => item.Level < h.Level - 3 && item.Rarity <= Rarity.Rare,
                _ => false
            };
        }

        public static string RuleLabel(BulkSalvageRule rule) => rule switch
        {
            BulkSalvageRule.CommonOnly => "Common",
            BulkSalvageRule.CommonAndMagic => "Common+Magic",
            _ => "< Lv-3"
        };

        public static SalvagePreview PreviewBulk(CharacterState h, BulkSalvageRule rule)
        {
            var preview = new SalvagePreview();
            if (h == null) return preview;
            long scrap = 0, dust = 0, crystals = 0;
            foreach (var item in h.Inventory)
            {
                if (!Matches(h, item, rule)) continue;
                GearYield(h, item, out int s, out int d, out int c);
                scrap += s; dust += d; crystals += c;
                preview.Matches.Add(item);
            }
            preview.Count = preview.Matches.Count;
            preview.Scrap = (int)Math.Min(int.MaxValue, scrap);
            preview.Dust = (int)Math.Min(int.MaxValue, dust);
            preview.Crystals = (int)Math.Min(int.MaxValue, crystals);
            return preview;
        }

        public static bool ExecuteBulk(CharacterState h, BulkSalvageRule rule, out SalvageUndoState undo)
        {
            undo = null;
            var preview = PreviewBulk(h, rule);
            if (preview.Count == 0 || !Fits(h.Scrap, preview.Scrap) || !Fits(h.ArcaneDust, preview.Dust) ||
                !Fits(h.VeiledCrystals, preview.Crystals)) return false;
            var removed = new HashSet<ItemData>(preview.Matches);
            h.Inventory.RemoveAll(removed.Contains);
            h.Scrap += preview.Scrap;
            h.ArcaneDust += preview.Dust;
            h.VeiledCrystals += preview.Crystals;
            undo = new SalvageUndoState
            {
                Items = preview.Matches, ScrapAdded = preview.Scrap, DustAdded = preview.Dust,
                CrystalsAdded = preview.Crystals
            };
            return true;
        }

        public static bool CanUndo(CharacterState h, SalvageUndoState undo) =>
            h != null && undo != null && undo.Items != null && undo.Items.Count > 0 &&
            h.Scrap >= undo.ScrapAdded && h.ArcaneDust >= undo.DustAdded && h.VeiledCrystals >= undo.CrystalsAdded &&
            InventoryService.CanRestore(h, undo.Items);

        // Atomic: either every item returns and the yield is taken back, or nothing changes.
        public static bool TryUndo(CharacterState h, SalvageUndoState undo)
        {
            if (!CanUndo(h, undo) || !InventoryService.TryRestore(h, undo.Items)) return false;
            h.Scrap -= undo.ScrapAdded;
            h.ArcaneDust -= undo.DustAdded;
            h.VeiledCrystals -= undo.CrystalsAdded;
            undo.Items = new List<ItemData>();
            undo.ScrapAdded = undo.DustAdded = undo.CrystalsAdded = 0;
            return true;
        }
    }
}
