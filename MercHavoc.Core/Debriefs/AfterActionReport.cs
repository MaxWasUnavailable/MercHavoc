using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Debriefs;

/// <summary>A deployed unit the after-action report offers to repair.</summary>
/// <param name="Unit">The unit.</param>
/// <param name="Fate">How it came back: <see cref="UnitFateKind.Returned" /> or <see cref="UnitFateKind.Recovered" /> as a wreck.</param>
/// <param name="Quote">What repairing it takes now; empty once it is repaired.</param>
/// <param name="Job">The job holding it, or null when it isn't in work.</param>
public sealed record UnitRepair(UnitInstance Unit, UnitFateKind Fate, RepairQuote Quote, ScheduledJob? Job);

/// <summary>The after-action report of an open debrief, where the player claims salvage and orders repairs.</summary>
public static class AfterActionReport
{
    /// <summary>
    ///     The units of <paramref name="debrief" /> the outfit still has that came back damaged or as wrecks, in debrief
    ///     order, and those repaired or otherwise in work since, so a repair ordered stays listed with its job. Locked
    ///     items on destroyed sections are priced by <paramref name="itemPrice" />.
    /// </summary>
    public static IReadOnlyList<UnitRepair> Repairs(Company company, Debrief debrief, RepairRates rates, Func<string, int>? itemPrice = null) =>
        debrief.Units
            .Where(fate => fate.Fate != UnitFateKind.Lost)
            .Select(fate => (fate, unit: company.Units.FirstOrDefault(u => u.Id == fate.UnitId)))
            .Where(entry => entry.unit != null)
            .Select(entry => new UnitRepair(entry.unit!, entry.fate.Fate, RepairQuote.For(entry.unit!, rates, itemPrice),
                company.Timeline.JobOf(entry.unit!.Id)))
            .Where(repair => !repair.Quote.IsEmpty || repair.Job != null)
            .ToList();
}
