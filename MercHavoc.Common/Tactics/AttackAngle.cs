using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Tactics;

/// <summary>An attack a vehicle looks for a place for.</summary>
/// <param name="From">Where the vehicle is.</param>
/// <param name="Given">Where its squad has it stand.</param>
/// <param name="Opponent">Where its target is.</param>
/// <param name="Facing">The way the target faces.</param>
/// <param name="Range">How far from the target the vehicle fights.</param>
/// <param name="Others">Where the other opponents its squad knows of are.</param>
public readonly record struct Attack(Vector2 From, Vector2 Given, Vector2 Opponent, Vector2 Facing, float Range, IReadOnlyList<Vector2> Others);

/// <summary>
///     Where a vehicle attacks its target from: at its range, on the side the target doesn't face, away from the other opponents
///     and not between them and the target. It keeps to a place until another is clearly better.
/// </summary>
public sealed class AttackAngle
{
    /// <summary>How far round from where its squad has it stand a vehicle goes, in degrees.</summary>
    public const float Sweep = 90f;

    // How far apart the angles looked at are, in degrees.
    private const float Step = 30f;

    // What a place is worth: 1 straight behind the target and 0 in front of it, less for the way there and per other opponent
    // within a distance of it, and less again with one on the other side of it from the target.
    private const float PerDistance = 0.006f;
    private const float PerOther = 0.35f;
    private const float Between = 0.4f;
    private const float OtherNear = 30f;

    // How much better another place has to be, and how far from its range the target may get before the place no longer serves.
    private const float Better = 0.25f;
    private const float RangeSlack = 6f;

    private Vector2? _kept;

    /// <summary>
    ///     The place to go for on <paramref name="attack" />, one that is <paramref name="usable" />; null without one that is.
    /// </summary>
    public Vector2? Next(Attack attack, Func<Vector2, bool> usable)
    {
        var way = attack.Given - attack.Opponent;
        if (way == Vector2.Zero)
            way = attack.From - attack.Opponent;
        if (way == Vector2.Zero)
            return null;
        way = Vector2.Normalize(way) * attack.Range;

        Vector2? best = null;
        var most = float.NegativeInfinity;
        if (_kept is { } kept && MathF.Abs(Vector2.Distance(kept, attack.Opponent) - attack.Range) <= RangeSlack && usable(kept))
            (best, most) = (kept, Worth(attack, kept) + Better);
        for (var angle = 0f; angle <= Sweep; angle += Step)
            for (var side = -1; side <= 1; side += 2)
            {
                var point = attack.Opponent + Vector2.Transform(way, Matrix3x2.CreateRotation(side * angle * MathF.PI / 180f));
                var worth = Worth(attack, point);
                if (worth > most && usable(point))
                    (best, most) = (point, worth);
            }

        return _kept = best;
    }

    /// <summary>Forgets the place, as when the target is another one.</summary>
    public void Forget() => _kept = null;

    private static float Worth(Attack attack, Vector2 point)
    {
        var from = Vector2.Normalize(point - attack.Opponent);
        var facing = attack.Facing == Vector2.Zero ? from : Vector2.Normalize(attack.Facing);
        var worth = (1f - Vector2.Dot(from, facing)) / 2f - Vector2.Distance(attack.From, point) * PerDistance;
        var between = false;
        foreach (var other in attack.Others)
        {
            var away = other - point;
            if (away.Length() > OtherNear)
                continue;
            worth -= PerOther;
            between |= Vector2.Dot(away, from) > 0f;
        }

        return between ? worth - Between : worth;
    }
}
