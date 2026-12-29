using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     What a squad has in sight: every place on the player's screen, which shows the ground from above, walls or not, and every
///     place within the radius of one of its eyes that <paramref name="isClear" /> from there.
/// </summary>
/// <param name="isClear">True for two points without terrain between them.</param>
public sealed class SquadSight(Func<Vector2, Vector2, bool> isClear)
{
    private readonly List<(Vector2 From, float Radius)> _eyes = [];

    /// <summary>The squad's eyes: where each is and how far it sees.</summary>
    public IReadOnlyList<(Vector2 From, float Radius)> Eyes => _eyes;

    /// <summary>The middle of the ground on the player's screen and half its size; null without one.</summary>
    public (Vector2 Middle, Vector2 Half)? Screen { get; set; }

    /// <summary>Adds an eye at <paramref name="from" /> that sees as far as <paramref name="radius" />.</summary>
    public void Add(Vector2 from, float radius) => _eyes.Add((from, radius));

    /// <summary>Forgets the eyes and the screen.</summary>
    public void Clear()
    {
        _eyes.Clear();
        Screen = null;
    }

    /// <summary>True if the squad has the place <paramref name="at" /> in sight.</summary>
    public bool Sees(Vector2 at)
    {
        if (Screen is var (middle, half) && Math.Abs(at.X - middle.X) <= half.X && Math.Abs(at.Y - middle.Y) <= half.Y)
            return true;
        foreach (var (from, radius) in _eyes)
            if (Vector2.Distance(at, from) <= radius && isClear(from, at))
                return true;
        return false;
    }
}
