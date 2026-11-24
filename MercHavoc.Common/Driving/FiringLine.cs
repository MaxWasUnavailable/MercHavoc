using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     A vehicle's place beside others that fire on a target. It steps aside across its line to the target, keeping the side
///     it starts with until it stands clear, changes side once when its way is blocked, and stands where it is when that one
///     is blocked too.
/// </summary>
public sealed class FiringLine
{
    private bool? _left;
    private bool _changed;

    /// <summary>
    ///     The place the vehicle at <paramref name="position" /> drives to, <paramref name="spacing" /> aside; null to stand.
    ///     It starts away from the <paramref name="others" /> that are nearer than the spacing, on the given side when they
    ///     are on none.
    /// </summary>
    /// <param name="position">Where the vehicle is.</param>
    /// <param name="target">What it fires on.</param>
    /// <param name="others">Where the vehicles it makes room for are.</param>
    /// <param name="spacing">The distance to keep from them.</param>
    /// <param name="left">True for the left, facing the target.</param>
    /// <param name="place">Where the vehicle can stand for a place aside, or null when that way is blocked.</param>
    public Vector2? Aside(Vector2 position, Vector2 target, IEnumerable<Vector2> others, float spacing, bool left, Func<Vector2, Vector2?> place)
    {
        var near = others.Where(other => Vector2.Distance(other, position) < spacing).ToList();
        if (near.Count == 0)
        {
            Reset();
            return null;
        }

        var ahead = target - position;
        if (ahead == Vector2.Zero)
            return null;
        var toLeft = new Vector2(-ahead.Y, ahead.X) / ahead.Length();
        if (_left == null)
        {
            var lean = near.Sum(other => Vector2.Dot(other - position, toLeft));
            _left = MathF.Abs(lean) > 0.1f ? lean < 0f : left;
        }

        var aside = Place();
        if (aside != null || _changed)
            return aside;
        _changed = true;
        _left = !_left;
        return Place();

        Vector2? Place() => place(position + toLeft * spacing * (_left.Value ? 1f : -1f));
    }

    /// <summary>Forgets the side.</summary>
    public void Reset()
    {
        _left = null;
        _changed = false;
    }
}
