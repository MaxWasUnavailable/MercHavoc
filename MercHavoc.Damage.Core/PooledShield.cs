using System;

namespace MercHavoc.Damage.Core;

/// <summary>
///     A vehicle's pooled shield as a hit of one damage type meets it: the shield takes the hit before anything else,
///     losing the damage times its modifier, and lets through what is left once it is down (the game's
///     <c>HealthHandler.ShieldDamage</c>). A shield at 0 lets every hit through; one with a modifier of 0 stops every hit.
/// </summary>
/// <param name="Current">The shield's current points.</param>
/// <param name="DamageModifier">The shield's damage modifier for the hit's damage type.</param>
public readonly record struct PooledShield(double Current, double DamageModifier)
{
    /// <summary>The part of a hit of <paramref name="damage" /> that passes the shield.</summary>
    public double Passed(double damage)
    {
        if (Current <= 0)
            return damage;
        return DamageModifier <= 0 ? 0 : Math.Max(0, damage - Current / DamageModifier);
    }

    /// <summary>The share of a hit of <paramref name="damage" /> that passes the shield; 1 for a hit of no damage.</summary>
    public double PassedShare(double damage) => damage > 0 ? Passed(damage) / damage : 1;
}
