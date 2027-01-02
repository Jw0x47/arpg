using Ashenfall.Core;

namespace Ashenfall.Items
{
    public static class FieldSalvage
    {
        public static string Label(int kind) => kind switch
        {
            0 => "Bent nails", 1 => "Torn cloth", 2 => "Broken glass", _ => ""
        };

        public static int UpgradeCost(int tier) => tier switch { 0 => 20, 1 => 60, _ => 0 };

        // A pile is atomic. Failed pickups remain on the ground for another pass.
        public static bool Collect(CharacterState h, int kind, int count)
        {
            if ((uint)kind > 2 || count <= 0) return false;
            if (h.SalvageTier == 2)
            {
                if (h.Scrap > int.MaxValue - count) return false;
                h.Scrap += count;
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

        public static bool Recycle(CharacterState h)
        {
            int count = h.JunkCount;
            if (count <= 0 || h.Scrap > int.MaxValue - count) return false;
            h.Scrap += count;
            h.BentNails = h.TornCloth = h.BrokenGlass = 0;
            return true;
        }

        public static bool Upgrade(CharacterState h)
        {
            int cost = UpgradeCost(h.SalvageTier);
            if (cost <= 0 || h.Scrap < cost) return false;
            h.Scrap -= cost;
            h.SalvageTier++;
            if (h.SalvageTier == 2) Recycle(h);
            return true;
        }
    }
}
