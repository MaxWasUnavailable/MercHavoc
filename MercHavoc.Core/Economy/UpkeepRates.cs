using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Text;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Economy;

/// <summary>
///     An outfit's monthly running costs in Scrip: a base amount for the outfit itself, what the upgrades of its base
///     cost, and an amount per unit on the roster, which can be set per chassis and which the unit's upkeep traits scale.
/// </summary>
public sealed class UpkeepRates
{
    private readonly Dictionary<string, int> _byChassis;

    /// <summary>Creates upkeep rates; <paramref name="byChassis" /> overrides <paramref name="perUnit" /> for those chassis.</summary>
    public UpkeepRates(int baseRate, int perUnit, IReadOnlyDictionary<string, int> byChassis)
    {
        Base = baseRate;
        PerUnit = perUnit;
        _byChassis = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var rate in byChassis)
            _byChassis[rate.Key] = rate.Value;
    }

    /// <summary>The monthly cost of the outfit itself, whatever its roster.</summary>
    public int Base { get; }

    /// <summary>The monthly cost of a unit whose chassis has no rate of its own.</summary>
    public int PerUnit { get; }

    /// <summary>The monthly cost of a unit of chassis <paramref name="chassis" />.</summary>
    public int ForChassis(string chassis) => _byChassis.TryGetValue(chassis, out var rate) ? rate : PerUnit;

    /// <summary>The monthly cost of <paramref name="unit" />: its chassis's, scaled by its upkeep traits.</summary>
    public int ForUnit(UnitInstance unit) =>
        (int)Math.Round(ForChassis(unit.Chassis) * TraitRules.Factor(unit.Changes.Traits, TraitEffectKind.Upkeep), MidpointRounding.AwayFromZero);

    /// <summary>
    ///     The month's upkeep for a roster of <paramref name="units" /> and <paramref name="upgrades" /> Scrip for those of the
    ///     base, with a line describing it ("base 8,000 + upgrades 4,500 + 3 units 7,500", without the upgrades at 0).
    /// </summary>
    public (int Amount, string Breakdown) Monthly(IReadOnlyCollection<UnitInstance> units, int upgrades)
    {
        var unitCost = units.Sum(ForUnit);
        return (Base + upgrades + unitCost,
            $"base {Formats.Amount(Base)}{(upgrades == 0 ? "" : $" + upgrades {Formats.Amount(upgrades)}")} + " +
            $"{units.Count} unit{(units.Count == 1 ? "" : "s")} {Formats.Amount(unitCost)}");
    }
}
