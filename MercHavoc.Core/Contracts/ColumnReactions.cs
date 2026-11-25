using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>What a convoy or escort spawn's units do from their column's contact on (<see cref="ColumnContact" />).</summary>
/// <param name="Speed">A factor on the speed they drive at.</param>
/// <param name="SplitFrom">The lowest contract difficulty the column's rear half takes a second way at (<see cref="ColumnSplit" />), or null for never.</param>
/// <param name="Hunt">The share of the escorts that leave the column and hunt the player's unit, rounded up.</param>
public sealed record ContactReaction(double Speed = 1, int? SplitFrom = null, double Hunt = 0)
{
    /// <summary>True when its units can split off in a contract of <paramref name="difficulty" />.</summary>
    public bool Splits(int difficulty) => difficulty >= SplitFrom;
}

/// <summary>What a unit of a column, convoy or escort, has met.</summary>
/// <param name="Sees">True once it has seen a unit of the player's side itself; what others report doesn't count.</param>
/// <param name="Hit">True once it was hit.</param>
/// <param name="Destroyed">True once it is destroyed; a unit that escaped isn't.</param>
public readonly record struct ColumnMeeting(bool Sees, bool Hit, bool Destroyed);

/// <summary>
///     How a column comes into contact: as soon as one of its units sees the player's side, is hit or is destroyed. It is in
///     contact from then on.
/// </summary>
public static class ColumnContact
{
    /// <summary>The place of the first of <paramref name="units" /> that brings their column into contact, or null while none does.</summary>
    public static int? MadeBy(IReadOnlyList<ColumnMeeting> units)
    {
        for (var i = 0; i < units.Count; i++)
            if (units[i].Sees || units[i].Hit || units[i].Destroyed)
                return i;
        return null;
    }

    /// <summary>
    ///     The places of the escorts that hunt when a <paramref name="share" /> of them does, rounded up: the nearest, by their
    ///     <paramref name="distances" /> to the player's unit.
    /// </summary>
    public static IReadOnlyList<int> Hunters(IReadOnlyList<float> distances, double share) =>
        Enumerable.Range(0, distances.Count).OrderBy(i => distances[i]).Take((int)Math.Ceiling(distances.Count * share)).ToList();
}

/// <summary>How a column splits: its rear half takes a second way (<see cref="ConvoyRoute.SecondWay" />).</summary>
public static class ColumnSplit
{
    /// <summary>A unit with no more than this left of its route stays on it.</summary>
    public const float MinLeft = 175f;

    /// <summary>
    ///     The places of the units that take the second way, given what each has left of its route: the half with the most,
    ///     rounded down, without those that have no more than <see cref="MinLeft" />. Of equals the later one is behind.
    /// </summary>
    public static IReadOnlyList<int> Rear(IReadOnlyList<float> remaining) =>
        Enumerable.Range(0, remaining.Count).OrderByDescending(i => remaining[i]).ThenByDescending(i => i)
            .Take(remaining.Count / 2).Where(i => remaining[i] > MinLeft).ToList();
}
