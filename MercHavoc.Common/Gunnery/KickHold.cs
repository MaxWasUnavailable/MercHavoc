using System;
using System.Numerics;

namespace MercHavoc.Common.Gunnery;

/// <summary>
///     When a weapon holds its fire for others on its vehicle: its recoil turns the hull, which carries them all, away from the
///     target at more than half the speed at which the turret they share brings them round, and those that wait to bear deal more
///     than it does. It holds for at most <see cref="Longest" />, so a target they never catch up with is fired on all the same.
/// </summary>
public sealed class KickHold
{
    /// <summary>How long a weapon holds its fire for others to come to bear, in seconds.</summary>
    public const float Longest = 4f;

    // The part of the turret's speed from which a kick keeps it from coming round.
    private const float Outrun = 0.5f;

    private float? _since;
    private float _asked;

    /// <summary>
    ///     How fast firing turns a hull, in degrees a second counter-clockwise: every shot spins it up, and its damping stops it.
    /// </summary>
    /// <param name="lever">Where the recoil acts, from the hull's centre of mass.</param>
    /// <param name="recoil">The impulse of a shot's recoil.</param>
    /// <param name="shotsPerSecond">How fast the weapon fires.</param>
    /// <param name="inertia">The hull's moment of inertia.</param>
    /// <param name="damping">The part of its spin the hull loses a second.</param>
    public static float TurnRate(Vector2 lever, Vector2 recoil, float shotsPerSecond, float inertia, float damping) =>
        inertia <= 0f || damping <= 0f ? 0f : (lever.X * recoil.Y - lever.Y * recoil.X) / inertia / damping * shotsPerSecond * (180f / (float)Math.PI);

    /// <summary>True if a <paramref name="kick" /> in degrees a second keeps a weapon <paramref name="off" /> its aim by so many degrees from bearing, on a turret that turns at <paramref name="speed" />.</summary>
    public static bool KeepsOff(float kick, float off, float speed) => kick * off < 0f && Math.Abs(kick) > speed * Outrun;

    /// <summary>
    ///     True while the weapon, dealing <paramref name="damage" />, holds its fire at <paramref name="time" /> for those it keeps from
    ///     bearing, which deal <paramref name="waiting" /> together; 0 once they all bear. A hold it wasn't asked about for as long as
    ///     <see cref="Longest" /> is over, so it holds afresh in its next fight.
    /// </summary>
    public bool Holds(float waiting, float damage, float time)
    {
        if (waiting <= 0f || time - _asked >= Longest)
            _since = null;
        _asked = time;
        if (waiting <= damage)
            return false;
        _since ??= time;
        return time - _since < Longest;
    }
}
