using Ashenfall.Core;

namespace Ashenfall.Progression
{
    // Persisted indices. Append to the end and migrate old saves before adding skills.
    public enum PracticeKind { Arms, Spellcraft, Scavenging, Artifice }

    public static class DistrictProgress
    {
        public const int MaxRank = 4;
        static readonly int[,] Goals =
        {
            { 5, 20, 60, 140 },
            { 5, 20, 60, 140 },
            { 10, 40, 120, 300 },
            { 3, 8, 16, 30 }
        };

        public static int Goal(PracticeKind skill, int rank) => rank == 0 ? 0 : Goals[(int)skill, rank - 1];

        public static int Rank(CharacterState h, PracticeKind skill)
        {
            int rank = 0;
            while (rank < MaxRank && h.Practice[(int)skill] >= Goal(skill, rank + 1)) rank++;
            return rank;
        }

        // Returns true only on promotion, so ordinary pickups never rebuild combat stats.
        public static bool Practice(CharacterState h, PracticeKind skill)
        {
            if (h.IsDead || (uint)skill >= 4) return false;
            int before = Rank(h, skill);
            if (before == MaxRank) return false;
            return ++h.Practice[(int)skill] == Goal(skill, before + 1);
        }

        public static int Available(CharacterState h)
        {
            int left = h.AttributeBudget;
            foreach (int points in h.Attributes) left -= points;
            return left;
        }

        public static bool Invest(CharacterState h, int index)
        {
            if (h.IsDead || (uint)index >= h.Attributes.Length || Available(h) <= 0) return false;
            h.Attributes[index]++;
            return true;
        }

        // Faction seals are banked on the hero, so an unextracted run rolls them back with everything else.
        public static int Seals(CharacterState h, int faction) =>
            h?.FactionSeals != null && (uint)faction < h.FactionSeals.Length ? h.FactionSeals[faction] : 0;

        public static long TotalSeals(CharacterState h)
        {
            long total = 0;
            if (h?.FactionSeals != null) foreach (int seals in h.FactionSeals) total += seals;
            return total;
        }

        public static bool AddSeals(CharacterState h, int faction, int count)
        {
            if (h == null || (uint)faction >= 6 || count <= 0) return false;
            h.EnsureArrays();
            if (h.FactionSeals[faction] > int.MaxValue - count) return false;
            h.FactionSeals[faction] += count;
            return true;
        }

        public static StatBlock Bonuses(CharacterState h)
        {
            var a = h.Attributes;
            int arms = Rank(h, PracticeKind.Arms), magic = Rank(h, PracticeKind.Spellcraft);
            int gather = Rank(h, PracticeKind.Scavenging), craft = Rank(h, PracticeKind.Artifice);
            return new StatBlock
            {
                Strength = a[0] * 4, Dexterity = a[1] * 5, Intelligence = a[2] * 4,
                MaxLife = a[3] * 12, Armor = a[3] * 6, MaxWard = a[4] * 6, ManaRegen = a[4] * .5f,
                PlunderBonusPercent = a[5] * 5, ItemRarityPercent = a[5] * 4 + craft * 5,
                MeleePhysicalPercent = arms * 5, AttackSpeedPercent = arms * 2,
                SpellDamagePercent = magic * 5, CooldownRecoveryPercent = magic * 2,
                PickupRadius = gather * .35f
            };
        }
    }
}
