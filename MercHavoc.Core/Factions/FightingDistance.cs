using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Factions;

/// <summary>A weapon of a vehicle as it counts for the distance the vehicle fights at.</summary>
/// <param name="Reach">How far its shots reach.</param>
/// <param name="Damage">The damage per second it deals while firing, reloads included.</param>
public sealed record WeaponReach(double Reach, double Damage);

/// <summary>
///     The distance a human faction's vehicle closes in to: its faction's or its own
///     (<see cref="Faction.FightingDistanceOf" />), as far as its weapons allow (<see cref="Of" />).
/// </summary>
public static class FightingDistance
{
    /// <summary>The fighting distance of a faction whose file sets none.</summary>
    public const double Default = 36;

    /// <summary>The shortest fighting distance a file may set.</summary>
    public const double Shortest = 5;

    /// <summary>The longest fighting distance a file may set: how far AI vehicles see opponents and fire at them.</summary>
    public const double Longest = 60;

    /// <summary>The share of a vehicle's damage that must reach its target from where it fights.</summary>
    public const double DamageShare = 0.5;

    /// <summary>A vehicle closes in to this fraction of the reach that limits it, so a target that moves stays in reach.</summary>
    public const double ReachFraction = 0.85;

    /// <summary>
    ///     The distance a vehicle with <paramref name="weapons" /> closes in to when it is to fight at
    ///     <paramref name="wanted" />: that distance, but no more than <see cref="ReachFraction" /> of the longest reach at
    ///     which weapons with at least <see cref="DamageShare" /> of its damage reach. Weapons that deal no damage don't count.
    /// </summary>
    public static double Of(double wanted, IReadOnlyCollection<WeaponReach> weapons)
    {
        var needed = weapons.Sum(weapon => weapon.Damage) * DamageShare;
        if (needed <= 0)
            return wanted;
        var limit = weapons.Where(weapon => weapon.Damage > 0).Select(weapon => weapon.Reach)
            .Where(reach => weapons.Where(weapon => weapon.Reach >= reach).Sum(weapon => weapon.Damage) >= needed)
            .Max();
        return Math.Min(wanted, limit * ReachFraction);
    }
}
