using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     What a squad reads from its leader's movement: the way it heads, from its last move of at least
///     <see cref="Step" />, and whether it stands still, having made no such move for <see cref="StillTime" />.
/// </summary>
public sealed class SquadLead
{
    /// <summary>The distance the leader must cover for a move.</summary>
    public const float Step = 4f;

    /// <summary>The time without a move after which the leader stands still, in seconds.</summary>
    public const float StillTime = 2f;

    private Vector2 _anchor;
    private float _movedAt = float.NegativeInfinity;

    /// <summary>A leader at <paramref name="position" /> that is taken to head along <paramref name="heading" /> until it moves.</summary>
    public SquadLead(Vector2 position, Vector2 heading)
    {
        _anchor = position;
        Heading = heading == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(heading);
    }

    /// <summary>The way the leader heads, of unit length; zero while it hasn't moved and nothing else was known.</summary>
    public Vector2 Heading { get; private set; }

    /// <summary>Records the leader at <paramref name="position" /> at <paramref name="time" />.</summary>
    public void Observe(Vector2 position, float time)
    {
        var moved = position - _anchor;
        if (moved.Length() < Step)
            return;
        Heading = Vector2.Normalize(moved);
        _anchor = position;
        _movedAt = time;
    }

    /// <summary>True if the leader has made no move for <see cref="StillTime" /> at <paramref name="time" />.</summary>
    public bool IsStill(float time) => time - _movedAt >= StillTime;
}
