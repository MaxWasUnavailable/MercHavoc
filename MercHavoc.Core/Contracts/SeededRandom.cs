using System;
using System.Collections.Generic;
using System.Linq;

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

    /// <summary>A sequence apart from this one that gives the values this one gives next.</summary>
    public SeededRandom Copy() => new(unchecked((long)_state));

    /// <summary>A whole number from <paramref name="min" /> to <paramref name="max" />, both included.</summary>
    public int Range(int min, int max)
    {
        if (max < min)
            throw new ArgumentOutOfRangeException(nameof(max), max, "max is below min");
        return min + (int)(NextULong() % (ulong)(max - min + 1));
    }

    /// <summary>A uniformly picked item.</summary>
    public T Pick<T>(IReadOnlyList<T> items) => items[Range(0, items.Count - 1)];

    /// <summary>The items in a random order, each as likely as any other.</summary>
    public IReadOnlyList<T> Shuffled<T>(IReadOnlyList<T> items)
    {
        var left = items.ToList();
        var shuffled = new List<T>();
        while (left.Count > 0)
        {
            var next = Range(0, left.Count - 1);
            shuffled.Add(left[next]);
            left.RemoveAt(next);
        }

        return shuffled;
    }

    /// <summary>An item picked with a probability in proportion to its <paramref name="weight" />; one of weight 0 is never picked.</summary>
    public T PickWeighted<T>(IReadOnlyList<T> items, Func<T, int> weight)
    {
        var roll = Range(1, items.Sum(weight));
        foreach (var item in items)
        {
            roll -= weight(item);
            if (roll <= 0)
                return item;
        }

        return items[items.Count - 1];
    }

    /// <summary>True with probability <paramref name="probability" />: never at 0 or below, always at 1 or above.</summary>
    public bool Chance(double probability) => (NextULong() >> 11) * (1.0 / (1UL << 53)) < probability;

    /// <summary>A sequence seeded from <paramref name="text" />, the same for the same text on every runtime.</summary>
    public static SeededRandom From(string text)
    {
        // FNV-1a over the UTF-16 code units.
        unchecked
        {
            var hash = 14695981039346656037UL;
            foreach (var c in text)
                hash = (hash ^ c) * 1099511628211UL;
            return new SeededRandom((long)hash);
        }
    }
}
