using System;
using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     A SplitMix64 random sequence. The same seed gives the same sequence on every runtime, so a seed in a save
///     generates the same contracts wherever it is read.
/// </summary>
public sealed class SeededRandom(long seed)
{
    private ulong _state = unchecked((ulong)seed);

    /// <summary>The next value of the sequence.</summary>
    public ulong NextULong()
    {
        unchecked
        {
            var z = _state += 0x9E3779B97F4A7C15;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return z ^ (z >> 31);
        }
    }

    /// <summary>A whole number from <paramref name="min" /> to <paramref name="max" />, both included.</summary>
    public int Range(int min, int max)
    {
        if (max < min)
            throw new ArgumentOutOfRangeException(nameof(max), max, "max is below min");
        return min + (int)(NextULong() % (ulong)(max - min + 1));
    }

    /// <summary>A uniformly picked item.</summary>
    public T Pick<T>(IReadOnlyList<T> items) => items[Range(0, items.Count - 1)];
}
