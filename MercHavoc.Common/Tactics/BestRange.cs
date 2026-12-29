using System;
using System.Collections.Generic;

namespace MercHavoc.Common.Tactics;

/// <summary>What a weapon does over distance.</summary>
/// <param name="Damage">The damage per second it deals on paper.</param>
/// <param name="Reach">How far its shots reach; infinite without a known limit.</param>
/// <param name="Spread">How far its shots stray to either side, in degrees.</param>
/// <param name="FallOffStart">From how far its damage falls off; infinite for a weapon whose damage doesn't.</param>
/// <param name="FallOffLength">Over what distance it does.</param>
/// <param name="FallOff">The part of the damage it loses by then.</param>
public readonly record struct WeaponRange(float Damage, float Reach, float Spread = 0f, float FallOffStart = float.PositiveInfinity, float FallOffLength = 0f, float FallOff = 0f);

/// <summary>From how far a vehicle's weapons together do the most.</summary>
public static class BestRange
{
    /// <summary>The nearest a vehicle goes to an opponent for it.</summary>
    public const float Nearest = 14f;

    // How far apart the distances looked at are, and the part of the most damage that is good enough to stand further off.
    private const float Step = 2f;
    private const float Enough = 0.95f;

    // The part of a weapon's reach a target that moves stays in.
    private const float ReachFraction = 0.85f;

    // How far an opponent's hull reaches to either side.
    private const float HullReach = 2.5f;

    /// <summary>
    ///     The furthest distance up to <paramref name="most" /> from which the <paramref name="weapons" /> deal nearly the most
    ///     damage they can; null for a vehicle without a weapon that deals any.
    /// </summary>
    public static float? Of(IReadOnlyCollection<WeaponRange> weapons, float most)
    {
        var best = 0f;
        for (var distance = Nearest; distance <= most; distance += Step)
            best = Math.Max(best, Damage(weapons, distance));
        if (best <= 0f)
            return null;
        var furthest = Nearest;
        for (var distance = Nearest; distance <= most; distance += Step)
            if (Damage(weapons, distance) >= best * Enough)
                furthest = distance;
        return furthest;
    }

    private static float Damage(IReadOnlyCollection<WeaponRange> weapons, float distance)
    {
        var damage = 0f;
        foreach (var weapon in weapons)
            if (distance <= weapon.Reach * ReachFraction)
                damage += weapon.Damage * Left(weapon, distance) * Hits(weapon.Spread, distance);
        return damage;
    }

    private static float Left(WeaponRange weapon, float distance) =>
        distance <= weapon.FallOffStart ? 1f : 1f - Math.Min((distance - weapon.FallOffStart) / Math.Max(weapon.FallOffLength, 1f), 1f) * weapon.FallOff;

    private static float Hits(float spread, float distance) =>
        spread <= 0f ? 1f : Math.Min(1f, MathF.Atan2(HullReach, distance) * 180f / MathF.PI / spread);
}
