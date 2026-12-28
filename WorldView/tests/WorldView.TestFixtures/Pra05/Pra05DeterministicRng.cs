namespace WorldView.TestFixtures.Pra05;

/// <summary>
/// SplitMix64 deterministic pseudo-random generator. Pinned so fixture geometry does not depend on
/// <see cref="System.Random"/> implementation changes across .NET versions or machines.
/// </summary>
public struct Pra05DeterministicRng
{
    private ulong _state;

    public Pra05DeterministicRng(ulong seed)
    {
        _state = seed;
    }

    public ulong NextUInt64()
    {
        unchecked
        {
            var z = (_state += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>Uniform double in [0, 1) using the upper 53 bits.</summary>
    public double NextUnitDouble()
    {
        return (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
    }

    public double NextRange(double minInclusive, double maxExclusive)
    {
        if (!double.IsFinite(minInclusive) || !double.IsFinite(maxExclusive) || maxExclusive < minInclusive)
            throw new ArgumentOutOfRangeException(nameof(minInclusive));
        return minInclusive + (maxExclusive - minInclusive) * NextUnitDouble();
    }

    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
            throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        var range = (ulong)((long)maxExclusive - minInclusive);
        return (int)((long)minInclusive + (long)(NextUInt64() % range));
    }
}