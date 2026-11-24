using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>Where vehicles that fire on a target stand, beside each other.</summary>
public static class FiringLine
{
    /// <summary>
    ///     The place <paramref name="spacing" /> beside <paramref name="position" />, as far from <paramref name="target" />,
    ///     on the side away from the <paramref name="others" /> that are nearer than <paramref name="spacing" />; on the
    ///     given side when they are on none. Null while no other is that near.
    /// </summary>
    /// <param name="position">Where the vehicle is.</param>
    /// <param name="target">What it fires on.</param>
    /// <param name="others">Where the vehicles it makes room for are.</param>
    /// <param name="spacing">The distance to keep from them.</param>
    /// <param name="left">True for the left, facing the target.</param>
    public static Vector2? Aside(Vector2 position, Vector2 target, IEnumerable<Vector2> others, float spacing, bool left)
    {
        var near = others.Where(other => Vector2.Distance(other, position) < spacing).ToList();
        var ahead = target - position;
        if (near.Count == 0 || ahead.LengthSquared() < spacing * spacing / 4f)
            return null;

        var toLeft = new Vector2(-ahead.Y, ahead.X) / ahead.Length();
        var lean = near.Sum(other => Vector2.Dot(other - position, toLeft));
        if (MathF.Abs(lean) > 0.1f)
            left = lean < 0f;
        // The angle, as seen from the target, of a chord of the spacing; clockwise for the vehicle's left.
        var angle = 2f * MathF.Asin(MathF.Min(1f, spacing / (2f * ahead.Length()))) * (left ? -1f : 1f);
        var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
        return target - new Vector2(ahead.X * cos - ahead.Y * sin, ahead.X * sin + ahead.Y * cos);
    }
}
