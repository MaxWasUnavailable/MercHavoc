using System.Collections.Generic;

namespace MercHavoc.Common.Gunnery;

/// <summary>A weapon a turret carries.</summary>
/// <param name="IsOwn">True for a weapon on the turret itself, false for one on another turret mounted on it.</param>
/// <param name="Damage">The damage per second the weapon deals.</param>
public readonly record struct TurretGun(bool IsOwn, float Damage)
{
    /// <summary>
    ///     The index in <paramref name="guns" /> of the weapon the turret is aimed for: the strongest of its own, or without one
    ///     the strongest it carries; null without a weapon.
    /// </summary>
    public static int? Pick(IReadOnlyList<TurretGun> guns)
    {
        int? best = null;
        for (var i = 0; i < guns.Count; i++)
            if (best is not { } b || (guns[i].IsOwn, guns[i].Damage).CompareTo((guns[b].IsOwn, guns[b].Damage)) > 0)
                best = i;
        return best;
    }
}
