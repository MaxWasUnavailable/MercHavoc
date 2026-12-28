using System;
using System.Collections.Generic;

namespace MercHavoc.Common.Driving;

/// <summary>
///     A weapon mount whose traverse doesn't go all the way round, with a target its weapon reaches; or the hull itself, with the
///     way it is to face as the target.
/// </summary>
/// <param name="Off">The target's angle from the middle of the mount's traverse, in degrees counter-clockwise.</param>
/// <param name="HalfWidth">How far the mount turns either side of the middle, in degrees; 0 for a fixed mount.</param>
/// <param name="Damage">The damage per second its weapon deals, which ranks it against the others.</param>
public readonly record struct NarrowMount(float Off, float HalfWidth, float Damage);

/// <summary>
///     When a vehicle that turns in place turns its hull to bring a narrow mount to bear on its target. Only a standing vehicle
///     turns: one with a way to drive, to give way or to back off goes there first, so its orders and its place come before
///     its aim. It turns for the mount dealing the most damage once the target lies more than half the fire cone outside that
///     mount's traverse, and keeps turning until the target is within the traverse or the hull has turned past it.
/// </summary>
public sealed class HullTurn
{
    /// <summary>
    ///     The angle from the way the hull faces at which the vehicle steers to turn, in degrees: at right angles the game's tank
    ///     controller turns the hull without engine force.
    /// </summary>
    public const float SteerAngle = 90f;

    private int _side;

    /// <summary>
    ///     The angle to steer at, in degrees counter-clockwise from the way the hull faces, to bring the strongest of
    ///     <paramref name="mounts" /> to bear; null to leave the hull as it is.
    /// </summary>
    /// <param name="standing">True while the vehicle stands with no way to drive, give way or back off.</param>
    /// <param name="mounts">The narrow mounts whose weapons reach the target.</param>
    /// <param name="cone">The angle off its aim within which a weapon fires, in degrees.</param>
    public float? Steer(bool standing, IReadOnlyList<NarrowMount> mounts, float cone)
    {
        if (!standing || mounts.Count == 0)
            return Stop();

        var mount = mounts[0];
        for (var i = 1; i < mounts.Count; i++)
            if (mounts[i].Damage > mount.Damage)
                mount = mounts[i];

        var side = Math.Sign(mount.Off);
        var outside = Math.Abs(mount.Off) - mount.HalfWidth;
        if (_side == 0 && outside > cone / 2f)
            _side = side;
        else if (_side != 0 && (outside <= 0f || side != _side))
            _side = 0;
        return _side == 0 ? null : _side * SteerAngle;
    }

    private float? Stop()
    {
        _side = 0;
        return null;
    }
}
