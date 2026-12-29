using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Common.Tactics;

/// <summary>Which of several opponents is the toughest.</summary>
public static class Toughest
{
    // The part of the most an opponent can take from which another one is as tough.
    private const float AsTough = 0.9f;

    /// <summary>
    ///     The index of the opponent that can take the most when whole (<c>Full</c>), of those about as tough the nearest; null for
    ///     none, or while all of them are about as tough.
    /// </summary>
    public static int? Of(IReadOnlyList<(float Full, float Distance)> opponents)
    {
        if (opponents.Count == 0)
            return null;
        var least = opponents.Max(opponent => opponent.Full) * AsTough;
        if (opponents.All(opponent => opponent.Full >= least))
            return null;
        return Enumerable.Range(0, opponents.Count).Where(i => opponents[i].Full >= least).OrderBy(i => opponents[i].Distance).First();
    }
}
