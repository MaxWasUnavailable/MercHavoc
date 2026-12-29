using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Units;

/// <summary>What repairs cost in Scrip and days.</summary>
/// <param name="SectionCost">Scrip to rebuild a section's structure from nothing; a damaged section costs its share of it.</param>
/// <param name="ArmorCost">Scrip to replace a section's full armor; damaged armor costs its share of it.</param>
/// <param name="DamagedSectionDays">Days to repair a section whose structure is damaged.</param>
/// <param name="DestroyedSectionDays">Days to rebuild a destroyed section.</param>
/// <param name="HullCost">Scrip to restore the hull from nothing to full condition; a damaged hull costs its share of it.</param>
/// <param name="HullDays">Days to restore the hull from nothing; a damaged hull takes its share of them, at least one.</param>
/// <param name="LockedItemShare">The share of its price a locked item on a destroyed section costs to restore.</param>
/// <param name="Factor">The factor on every cost where the repair is done.</param>
public sealed record RepairRates(int SectionCost, int ArmorCost, int DamagedSectionDays, int DestroyedSectionDays, int HullCost, int HullDays,
    double LockedItemShare = 0, double Factor = 1);

/// <summary>One part of a repair: a section or the hull, with its cost and days.</summary>
public sealed record RepairLine(string Part, int Cost, int Days);

/// <summary>What repairing a unit's damage takes: a line per damaged section and one for the hull, in that order.</summary>
public sealed record RepairQuote(IReadOnlyList<RepairLine> Lines)
{
    /// <summary>The part name of the hull's line.</summary>
    public const string Hull = "hull";

    /// <summary>Scrip the repair costs.</summary>
    public int Cost => Lines.Sum(line => line.Cost);

    /// <summary>Days the unit is in work for the repair; 0 for armor only.</summary>
    public int Days => Lines.Sum(line => line.Days);

    /// <summary>True if the unit has nothing to repair.</summary>
    public bool IsEmpty => Lines.Count == 0;

    /// <summary>Whether <paramref name="unit" /> has anything to repair.</summary>
    public static bool IsNeeded(UnitInstance unit) => unit.Condition < 1 || unit.Wrecked || unit.Sections.Any(s => s.Structure < 1 || s.Armor < 1);

    /// <summary>
    ///     The repair of <paramref name="unit" /> at <paramref name="rates" />: each damaged or destroyed section, and the
    ///     hull if its condition is below full or the unit is a wreck. A destroyed section's line includes restoring the
    ///     locked items it carried, at the rates' share of each item's price by <paramref name="itemPrice" /> (none
    ///     without it). The unit's repair cost traits scale every line's cost.
    /// </summary>
    public static RepairQuote For(UnitInstance unit, RepairRates rates, Func<string, int>? itemPrice = null)
    {
        var factor = rates.Factor * TraitRules.Factor(unit.Changes.Traits, TraitEffectKind.RepairCost);
        var lines = unit.Sections
            .Where(s => s.Structure < 1 || s.Armor < 1)
            .Select(s => new RepairLine(s.Section,
                Round(factor * (rates.SectionCost * (1 - Clamp(s.Structure)) + rates.ArmorCost * (1 - Clamp(s.Armor)) +
                                rates.LockedItemShare * s.LockedItems.Sum(item => itemPrice?.Invoke(item) ?? 0))),
                s.Destroyed ? rates.DestroyedSectionDays : s.Structure < 1 ? rates.DamagedSectionDays : 0))
            .ToList();
        if (unit.Condition < 1 || unit.Wrecked)
        {
            var lost = 1 - Clamp(unit.Condition);
            lines.Add(new RepairLine(Hull, Round(factor * rates.HullCost * lost), Math.Max(1, (int)Math.Ceiling(rates.HullDays * lost - 1e-9))));
        }

        return new RepairQuote(lines);
    }

    private static double Clamp(double fraction) => Math.Min(1, Math.Max(0, fraction));

    private static int Round(double scrip) => (int)Math.Round(scrip, MidpointRounding.AwayFromZero);
}

/// <summary>Why a repair was refused.</summary>
public enum RepairRefusal
{
    /// <summary>It wasn't: the repair was carried out.</summary>
    None,

    /// <summary>The unit has no damage.</summary>
    NothingToRepair,

    /// <summary>The unit is in work on another job.</summary>
    UnitInWork,

    /// <summary>Items on the unit's destroyed sections haven't rolled for survival yet.</summary>
    ItemsAtRisk,

    /// <summary>The funds don't cover the cost.</summary>
    InsufficientFunds,

    /// <summary>The engineering bay has no room for another job.</summary>
    BaysBusy
}

/// <summary>The outcome of repairing a unit. A refused repair changes nothing.</summary>
/// <param name="Unit">The unit repaired.</param>
/// <param name="Quote">What the repair takes.</param>
/// <param name="Refusal">Why the repair was refused, or <see cref="RepairRefusal.None" />.</param>
/// <param name="Job">The job holding the unit until the repair is done, or null if it takes no time or was refused.</param>
public sealed record RepairOutcome(UnitInstance Unit, RepairQuote Quote, RepairRefusal Refusal, RepairJob? Job)
{
    /// <summary>True if the repair was carried out.</summary>
    public bool Succeeded => Refusal == RepairRefusal.None;
}
