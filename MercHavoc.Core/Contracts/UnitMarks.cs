using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>When the marks of a destroy objective's units show: from the start, or once a unit of the squad comes up close.</summary>
/// <param name="FromDifficulty">The lowest contract difficulty they show only up close at.</param>
/// <param name="Within">How close a unit of the squad comes to one, with it in sight.</param>
public sealed record MarkReveal(int FromDifficulty, double Within)
{
    /// <summary>How close when the content doesn't say.</summary>
    public const double DefaultWithin = 90;
}

/// <summary>A living unit a destroy objective counts, by its id and where it is.</summary>
public readonly record struct MarkedUnit(int Id, Vector2 Position);

/// <summary>
///     Which of a destroy objective's units are marked: all of them, or, from the difficulty of <paramref name="reveal" /> on,
///     those seen up close by a unit of the squad. A unit stays marked once it is. <paramref name="difficulty" /> is the
///     contract's.
/// </summary>
public sealed class UnitMarks(MarkReveal? reveal, int difficulty)
{
    private readonly HashSet<int> _seen = [];

    /// <summary>
    ///     The ids of the <paramref name="living" /> units that are marked now, given where the units of the
    ///     <paramref name="squad" /> are and whether one place is <paramref name="inSight" /> of another, asked only for units
    ///     close enough that aren't marked yet.
    /// </summary>
    public IReadOnlyList<int> Update(IEnumerable<MarkedUnit> living, IReadOnlyCollection<Vector2> squad, Func<Vector2, Vector2, bool> inSight) =>
        living.Where(unit => IsMarked(unit, squad, inSight)).Select(unit => unit.Id).ToList();

    private bool IsMarked(MarkedUnit unit, IEnumerable<Vector2> squad, Func<Vector2, Vector2, bool> inSight)
    {
        if (reveal == null || difficulty < reveal.FromDifficulty || _seen.Contains(unit.Id))
            return true;
        return squad.Any(from => Vector2.Distance(from, unit.Position) <= reveal.Within && inSight(from, unit.Position)) && _seen.Add(unit.Id);
    }
}
