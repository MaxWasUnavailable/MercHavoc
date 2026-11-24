using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Items;

/// <summary>What locks a weapon as it fires (<see cref="WeaponLockout" />).</summary>
/// <param name="JamChance">The chance, 0 to 1, that a round jams it.</param>
/// <param name="OverheatShots">The rounds from cold to its heat limit; 0 for a weapon that doesn't overheat.</param>
/// <param name="CoolSeconds">The seconds from the limit to cold.</param>
public sealed record WeaponFaults(double JamChance, int OverheatShots, double CoolSeconds)
{
    /// <summary>True if the weapon heats up.</summary>
    public bool CanOverheat => OverheatShots > 0;

    /// <summary>
    ///     The faults <paramref name="traits" /> give a weapon: their jam chances added up, and of their overheat effects the
    ///     fewest rounds and the longest cooling.
    /// </summary>
    public static WeaponFaults Of(IReadOnlyCollection<Trait> traits)
    {
        var overheats = TraitRules.Effects(traits, TraitEffectKind.Overheat).ToList();
        return new WeaponFaults(
            Math.Min(1, TraitRules.Effects(traits, TraitEffectKind.Jam).Sum(effect => effect.Amount) / 100),
            overheats.Count == 0 ? 0 : (int)overheats.Min(effect => effect.Amount),
            overheats.Count == 0 ? 0 : overheats.Max(effect => effect.CoolSeconds ?? 0));
    }
}
