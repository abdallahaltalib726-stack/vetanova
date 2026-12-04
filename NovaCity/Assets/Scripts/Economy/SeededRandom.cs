namespace Vetanova.Economy
{
    /// <summary>
    /// Small deterministic random generator (xorshift32). Same seed gives the same
    /// day on every device and on a future server, which the plan's
    /// "server-authoritative, deterministic" simulation needs. System.Random is not
    /// guaranteed to give the same numbers across .NET runtimes.
    /// </summary>
    public sealed class SeededRandom
    {
        private uint _state;

        public SeededRandom(int seed)
        {
            _state = (uint)seed;
            if (_state == 0) _state = 0x9E3779B9u;
            // Warm up so close seeds diverge.
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>Uniform int in [minInclusive, maxExclusive).</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Rough bell curve in [-1, 1] (average of three uniforms).</summary>
        public float NextCentered() => (NextFloat() + NextFloat() + NextFloat()) / 1.5f - 1f;
    }
}
