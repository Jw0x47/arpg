using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using static Ashenfall.Core.VaultProgressKind;

namespace Ashenfall.Game
{
    public static class VaultChallenges
    {
        // All templates have these sources, even without side chambers or a second Omega.
        // Counts are bounded by the minimum guaranteed placements across generator seeds.
        static readonly (VaultProgressKind kind, string label, int target)[] Goals =
        {
            (Kills, "Slay vault monsters", 8), (Champions, "Slay Crown Champions", 2),
            (Guardians, "Defeat the Guardian", 1), (Chests, "Open chests", 6),
            (WoodenChests, "Open Wooden chests", 2), (OrnateChests, "Open Ornate chests", 2),
            (GildedChests, "Open Gilded chests", 2), (LivingChests, "Open Living chests", 2),
            (AltarChests, "Open an Altar chest", 1), (CoinPiles, "Gather coin piles", 2),
            (VaultOres, "Mine ore clusters", 2), (SpawnersShattered, "Shatter runic cages", 2),
            (SpawnersFizzled, "Exhaust a cage", 1), (Updrafts, "Ride different updrafts", 2),
            (DungeonDoors, "Open a skull gate", 1), (PatronBlessings, "Earn a blessing", 1),
            (Objectives, "Finish the objective", 1), (ChallengeRooms, "Enter a Challenge room", 1),
            (OmegaRooms, "Find an Omega room", 1)
        };

        public static BingoCardState GenerateBingo(int seed)
        {
            var card = new BingoCardState { Seed = seed };
            var rng = new DeterministicRng(seed ^ 0x47ac7);
            var pool = Goals.ToArray();
            for (int i = 0; i < card.Tiles.Length; ++i)
            {
                int j = rng.Range(i, pool.Length);
                (pool[j], pool[i]) = (pool[i], pool[j]);
                var (kind, label, target) = pool[i];
                card.Tiles[i] = new BingoTileState { Kind = kind, Label = label, Target = target };
            }
            return card;
        }

        public static int CountLines(BingoCardState card)
        {
            var tiles = card.Tiles;
            int Line(int start, int step) => tiles[start].Complete && tiles[start+step].Complete &&
                tiles[start+step*2].Complete ? 1 : 0;
            int count = Line(0, 4) + Line(2, 2);
            for (int i = 0; i < 3; i++) count += Line(i*3, 1) + Line(i, 3);
            return count;
        }

        public static CompletionCrateTier CrateTier(int lines) => lines >= 2 ? CompletionCrateTier.Omega :
            lines == 1 ? CompletionCrateTier.Gilded : CompletionCrateTier.Standard;

        public static bool Advance(BingoCardState card, VaultProgressKind kind)
        {
            bool changed = false;
            foreach (var tile in card.Tiles)
            {
                if (tile.Kind != kind || tile.Complete) continue;
                tile.Progress++;
                changed = true;
            }
            if (changed) card.CompletedLines = CountLines(card);
            return changed;
        }

        public static BountyData RollBounty(int seed, int roll, List<BountyData> current)
        {
            var rng = new DeterministicRng(unchecked((seed ^ 0x54a5) + roll * 7919));
            int start = rng.Range(0, Goals.Length);
            // Exclude the old contract too, so a reroll always changes the task.
            for (int i = 0; i < Goals.Length; ++i)
            {
                var (kind, label, target) = Goals[(start + i) % Goals.Length];
                if (current.Exists(b => b.Kind == kind)) continue;
                return new BountyData { Kind = kind, Label = label, Target = target,
                    RewardGold = rng.Range(65, 111), RewardExperience = rng.Range(80, 151) };
            }
            throw new System.InvalidOperationException("No available bounty.");
        }
    }
}
