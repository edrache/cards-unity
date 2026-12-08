using System;

namespace OsrDungeon.Generation
{
    /// <summary>
    /// SplitMix64 generator. Used instead of System.Random / UnityEngine.Random so the sequence is
    /// identical across runtimes, platforms and Unity versions.
    /// </summary>
    public sealed class SeededRandom
    {
        private ulong state;

        public SeededRandom(int seed)
        {
            state = unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL);
        }

        /// <summary>Derives an independent, stable seed from a base seed and a salt.</summary>
        public static int Derive(int seed, int salt)
        {
            var random = new SeededRandom(unchecked(seed * 31 + salt));
            return unchecked((int)random.NextULong());
        }

        public ulong NextULong()
        {
            unchecked
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Returns a value in [0, maxExclusive).</summary>
        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxExclusive));

            return (int)(NextULong() % (ulong)maxExclusive);
        }

        /// <summary>Returns a value in [minInclusive, maxInclusive].</summary>
        public int Range(int minInclusive, int maxInclusive)
        {
            if (maxInclusive < minInclusive)
                throw new ArgumentOutOfRangeException(nameof(maxInclusive));

            return minInclusive + Next(maxInclusive - minInclusive + 1);
        }

        /// <summary>Returns a value in [0, 1).</summary>
        public double NextDouble()
        {
            return (NextULong() >> 11) * (1.0 / (1UL << 53));
        }
    }
}
