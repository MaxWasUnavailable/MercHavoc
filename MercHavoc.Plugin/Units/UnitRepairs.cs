using System;
using System.Linq;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Units;

/// <summary>Repairs of the active outfit's units, for the menu tabs and the debug channel.</summary>
/// <remarks>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</remarks>
internal static class UnitRepairs
{
    /// <summary>What repairs cost where the outfit stands, or null without repair rates.</summary>
    public static RepairRates? Rates => EconomyRates.Repair is { } rates ? rates with { Factor = OutfitMarket.RepairFactor } : null;

    /// <summary>What repairing <paramref name="unit" /> takes now, or null without repair rates.</summary>
    public static RepairQuote? Quote(UnitInstance unit) => Rates is { } rates ? RepairQuote.For(unit, rates, OutfitMarket.ItemPrice) : null;

    /// <summary>"left arm (1,500 Scrip, 3 days), hull (900 Scrip, 1 day); total 2,400 Scrip, 4 days".</summary>
    public static string Describe(RepairQuote quote) =>
        $"{string.Join(", ", quote.Lines.Select(line => $"{SectionNames.Display(line.Part)} ({MercText.Scrip(line.Cost)}, {MercText.Days(line.Days)})"))}; " +
        $"total {MercText.Scrip(quote.Cost)}, {MercText.Days(quote.Days)}";

    /// <summary>
    ///     Repairs the unit <paramref name="unitId" /> and saves the company; a refused repair throws with the reason.
    ///     Items on its destroyed sections that no debrief rolled (a contract settled without one) roll for survival
    ///     first, and the roll is saved also when the repair is refused.
    /// </summary>
    public static RepairOutcome Repair(int unitId)
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        var rolled = false;
        if (company.Units.FirstOrDefault(u => u.Id == unitId) is { } atRisk && Debriefing.HasItemsAtRisk(atRisk) &&
            !company.HasEnded && company.Timeline.JobOf(unitId) == null && OutfitDebrief.Rules is { } rules)
        {
            var lost = Debriefing.RollItemsAtRisk(company, unitId, rules.Losses);
            rolled = true;
            MercHavocPlugin.Log.Info($"Rolled the items on the destroyed sections of unit {atRisk} before its repair; lost [{string.Join(", ", lost.Select(GameContent.Names()))}]");
        }

        var outcome = ActiveOutfit.Repair(unitId);
        if (!outcome.Succeeded)
        {
            if (rolled)
                ActiveOutfit.Save();
            throw new InvalidOperationException(Refusal(company, outcome));
        }

        MercHavocPlugin.Log.Info($"Repaired unit {outcome.Unit}: {Describe(outcome.Quote)}" +
                                 (outcome.Job == null ? "" : $", in work until day {outcome.Job.Completes.Day}"));
        return outcome;
    }

    private static string Refusal(Company company, RepairOutcome outcome) => outcome.Refusal switch
    {
        RepairRefusal.NothingToRepair => $"{outcome.Unit.Name} has nothing to repair.",
        RepairRefusal.ItemsAtRisk => $"The weapons on {outcome.Unit.Name}'s destroyed sections can't be checked while the debrief rules are unavailable; see the log.",
        RepairRefusal.UnitInWork =>
            $"{outcome.Unit.Name} is in work until {MercText.Day(company.Timeline.JobOf(outcome.Unit.Id)!.Completes)}.",
        RepairRefusal.InsufficientFunds =>
            $"Repair costs {MercText.Scrip(outcome.Quote.Cost)}; funds {MercText.Scrip(company.Funds)}.",
        RepairRefusal.BaysBusy => MercText.BerthsTaken(company),
        _ => $"The repair of {outcome.Unit.Name} was refused."
    };
}
