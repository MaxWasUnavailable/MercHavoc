using System;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Where a tank or wheeled vehicle steers when its way lies further round than <see cref="BackOff.ReverseAngle" />, past
///     which the game's controllers reverse toward it. With its tail at an obstacle, or with further to go than it would
///     reverse (<see cref="Reversing" />), it turns forward toward the way at <see cref="SteerAngle" /> instead, and keeps turning until the way is ahead of the
///     reverse angle or its nose meets an obstacle.
/// </summary>
public sealed class ForwardTurn
{
    /// <summary>The angle from the way it faces at which the vehicle turns forward, in degrees.</summary>
    public const float SteerAngle = 95f;

    /// <summary>The furthest a squad member reverses to a point rather than turn round.</summary>
    public const float Reversing = 9f;

    /// <summary>
    ///     The least drive input with which a squad member turns round for a far way, since a wheeled vehicle turns only as fast
    ///     as it drives.
    /// </summary>
    public const float Input = 0.7f;

    // A turn for a far way ends well ahead of the reverse angle, so the vehicle doesn't change between forward and reverse there.
    private const float FarAhead = 90f;

    private bool _turning;
    private bool _nosed;

    /// <summary>
    ///     The angle to steer at, in degrees counter-clockwise from the way the vehicle faces, for a way
    ///     <paramref name="way" /> degrees round, with its nose or tail at an obstacle, or <paramref name="far" /> to go.
    /// </summary>
    public float Steer(float way, bool noseBlocked, bool tailBlocked, bool far = false)
    {
        var ahead = Math.Abs(way) <= (_turning && far ? FarAhead : BackOff.ReverseAngle);
        if (ahead || noseBlocked)
        {
            _turning = false;
            _nosed = !ahead;
        }
        else if (tailBlocked || far && !_nosed)
        {
            _turning = true;
            _nosed = false;
        }

        return _turning ? (way < 0f ? -SteerAngle : SteerAngle) : way;
    }

    /// <summary>Ends a turn, as when the vehicle takes a new way.</summary>
    public void Reset() => _turning = _nosed = false;
}
