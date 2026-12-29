using System;

namespace MercHavoc.Core.Squads;

/// <summary>
///     Slows the game down and gives it back its speed. The speed is the game's to set as well (a pause, the end of a mission, a
///     scene load): one it sets meanwhile stands, and ends the slowing.
/// </summary>
public sealed class SlowedTime
{
    /// <summary>The part of its speed the game runs at while it is slowed.</summary>
    public const float Factor = 0.3f;

    private (float Before, float Slowed)? _speeds;

    /// <summary>True from <see cref="Begin" /> to <see cref="End" />.</summary>
    public bool Active => _speeds != null;

    /// <summary>Slows a game that runs at <paramref name="speed" />; returns the speed to set.</summary>
    public float Begin(float speed)
    {
        if (_speeds != null)
            return speed;
        _speeds = (speed, speed * Factor);
        return speed * Factor;
    }

    /// <summary>True while the game, at <paramref name="speed" />, still runs as slowed.</summary>
    public bool Holds(float speed) => _speeds is { } speeds && Math.Abs(speed - speeds.Slowed) < 0.0001f;

    /// <summary>
    ///     Keeps a game that runs at <paramref name="speed" /> slowed while <paramref name="wanted" />; returns the speed to set.
    ///     One the game sets meanwhile stands until it is back at full speed.
    /// </summary>
    public float Keep(bool wanted, float speed)
    {
        if (Active && (!wanted || !Holds(speed)))
            speed = End(speed);
        return wanted && !Active && speed == 1f ? Begin(speed) : speed;
    }

    /// <summary>Ends the slowing; returns the speed to set: the one before, or <paramref name="speed" /> if something else set it.</summary>
    public float End(float speed)
    {
        var before = Holds(speed) ? _speeds!.Value.Before : speed;
        _speeds = null;
        return before;
    }
}
