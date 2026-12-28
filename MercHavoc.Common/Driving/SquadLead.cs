using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     What a squad reads from its leader's movement: the way it heads, from its last move of at least
///     <see cref="Step" />, how fast it moves, and whether it stands still, having drifted less than <see cref="Drift" /> for
///     <see cref="StillTime" />, so a creeping leader counts as moving.
/// </summary>
public sealed class SquadLead
{
    /// <summary>The distance the leader must cover for a move that sets its heading.</summary>
    public const float Step = 4f;

    /// <summary>The distance the leader may drift while standing still.</summary>
    public const float Drift = 1f;

    /// <summary>The time without drifting after which the leader stands still, in seconds.</summary>
    public const float StillTime = 2f;

    /// <summary>The time over which its velocity is smoothed, in seconds.</summary>
    public const float SmoothTime = 0.4f;

    private Vector2 _anchor;
    private Vector2 _stillAnchor;
    private float _movedAt = float.NegativeInfinity;
    private Vector2 _last;
    private float? _lastTime;

    /// <summary>A leader at <paramref name="position" /> that is taken to head along <paramref name="heading" /> until it moves.</summary>
    public SquadLead(Vector2 position, Vector2 heading)
    {
        _anchor = position;
        _stillAnchor = position;
        _last = position;
        Heading = heading == Vector2.Zero ? Vector2.Zero : Vector2.Normalize(heading);
    }

    /// <summary>The way the leader heads, of unit length; zero while it hasn't moved and nothing else was known.</summary>
    public Vector2 Heading { get; private set; }

    /// <summary>The leader's velocity, smoothed over <see cref="SmoothTime" />.</summary>
    public Vector2 Velocity { get; private set; }

    /// <summary>True while the leader moves at <see cref="GiveWay.Moving" /> or faster.</summary>
    public bool IsMoving => Velocity.Length() >= GiveWay.Moving;

    /// <summary>The moves the leader has made, each setting its heading.</summary>
    public int Moves { get; private set; }

    /// <summary>Records the leader at <paramref name="position" /> at <paramref name="time" />.</summary>
    public void Observe(Vector2 position, float time)
    {
        if (time > _lastTime)
        {
            var passed = time - _lastTime.Value;
            Velocity = Vector2.Lerp(Velocity, (position - _last) / passed, 1f - MathF.Exp(-passed / SmoothTime));
        }

        _last = position;
        _lastTime = time;
        if (Vector2.Distance(position, _stillAnchor) >= Drift)
        {
            _stillAnchor = position;
            _movedAt = time;
        }

        var moved = position - _anchor;
        if (moved.Length() < Step)
            return;
        Heading = Vector2.Normalize(moved);
        _anchor = position;
        Moves++;
    }

    /// <summary>True if the leader has drifted less than <see cref="Drift" /> for <see cref="StillTime" /> at <paramref name="time" />.</summary>
    public bool IsStill(float time) => time - _movedAt >= StillTime;
}
