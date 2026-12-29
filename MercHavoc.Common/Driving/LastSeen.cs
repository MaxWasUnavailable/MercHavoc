using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where a squad last saw an opponent, first <paramref name="at" />, and whether it has lost it: when it hasn't seen it for
///     <see cref="LostAfter" /> seconds while it had that place in sight.
/// </summary>
public sealed class LastSeen(Vector2 at)
{
    /// <summary>How long the squad looks at the place the opponent is gone from before it counts as lost, in seconds.</summary>
    public const float LostAfter = 3f;

    private float? _goneSince;

    /// <summary>Where the opponent was last seen.</summary>
    public Vector2 At { get; private set; } = at;

    /// <summary>When the opponent was last seen; negative infinity before it has been.</summary>
    public float Time { get; private set; } = float.NegativeInfinity;

    /// <summary>True once the opponent is lost.</summary>
    public bool Lost { get; private set; }

    /// <summary>
    ///     Takes note at <paramref name="time" /> of where the opponent is <paramref name="seen" />, null while nobody sees it, and
    ///     of whether anybody has the place it was last seen at <paramref name="inSight" />.
    /// </summary>
    public void Observe(float time, Vector2? seen, bool inSight)
    {
        if (seen is { } now)
            (At, Time) = (now, time);
        if (seen != null || !inSight)
        {
            _goneSince = null;
            return;
        }

        _goneSince ??= time;
        Lost |= time - _goneSince >= LostAfter;
    }
}
