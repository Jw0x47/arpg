using System;

namespace Ashenfall.Core
{
    // Per-system stream, independent of UnityEngine.Random and .NET runtime versions.
    // A Weyl sequence with the MurmurHash3 finalizer allows every seed including zero.
    public sealed class DeterministicRng
    {
        public int State { get; private set; }

        public DeterministicRng(int seed) => State = seed;

        public uint NextUInt()
        {
            unchecked
            {
                State += (int)0x9e3779b9u;
                uint x = (uint)State;
                x = (x ^ (x >> 16)) * 0x85ebca6bu;
                x = (x ^ (x >> 13)) * 0xc2b2ae35u;
                return x ^ (x >> 16);
            }
        }

        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        public int Range(int minInclusive, int maxExclusive)
        {
            if (minInclusive >= maxExclusive) throw new ArgumentOutOfRangeException(nameof(maxExclusive));
            uint width = (uint)((long)maxExclusive - minInclusive);
            // Reject the incomplete interval to avoid modulo bias.
            uint threshold = unchecked(0u - width) % width;
            uint sample;
            do sample = NextUInt(); while (sample < threshold);
            return (int)(minInclusive + (long)(sample % width));
        }

        public bool Chance(float probability) => NextFloat() < probability;
    }
}
