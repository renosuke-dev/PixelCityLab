namespace PixelCity.Behavior
{
    /// <summary>
    /// 乱数（PCG32）。System.Random と違って実装が固定なので、同じ種からは、どの環境でも同じ列が出る。
    /// 住民ごとに別の列を持たせる（住民を増やしても、ほかの住民の乱数が変わらないようにするため）。
    /// </summary>
    public sealed class Rng
    {
        const ulong Multiplier = 6364136223846793005UL;
        const ulong Increment = 1442695040888963407UL;
        ulong _state;

        public Rng(ulong seed)
        {
            _state = 0UL;
            NextUInt();
            _state += seed;
            NextUInt();
        }

        /// <summary>全体の種と番号から、別々の列の種を作る（SplitMix64）。</summary>
        public static ulong DeriveSeed(ulong seed, ulong stream)
        {
            ulong z = seed + 0x9E3779B97F4A7C15UL * (stream + 1UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public uint NextUInt()
        {
            ulong old = _state;
            _state = unchecked(old * Multiplier + Increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (xorShifted >> rot) | (xorShifted << ((-rot) & 31));
        }

        /// <summary>0 以上 1 未満。</summary>
        public double NextDouble() => NextUInt() / 4294967296.0;

        public double Range(double min, double max) => min + (max - min) * NextDouble();

        /// <summary>minInclusive 以上 maxExclusive 未満の整数。</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }
    }
}
