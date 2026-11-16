using System.Globalization;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.UI;

/// <summary>How merc mode writes dates, amounts, timeline events, contract endings and unit states for the player.</summary>
internal static class MercText
{
    /// <summary>"Month 2, day 7 (day 37)".</summary>
    public static string Date(CalendarDate date) => $"Month {date.Month}, day {date.DayOfMonth} (day {date.Day})";

    /// <summary>"1,250 Scrip".</summary>
    public static string Scrip(int amount) => $"{amount.ToString("N0", CultureInfo.InvariantCulture)} Scrip";

    /// <summary>"+1,250" or "-300".</summary>
    public static string Signed(int amount) => amount.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);

    /// <summary>"1 day" or "3 days".</summary>
    public static string Days(int days) => days == 1 ? "1 day" : $"{days} days";

    /// <summary>"today", "tomorrow" or "in 3 days".</summary>
    public static string DaysLeft(CalendarDate today, CalendarDate date) => (date.Day - today.Day) switch
    {
        <= 0 => "today",
        1 => "tomorrow",
        var days => $"in {days} days"
    };

    /// <summary>
    ///     What happens at <paramref name="timelineEvent" />: "Refit of #1 Creaker done", "Repair of #1 Creaker done" or
    ///     "Upkeep due: 15,500 Scrip", with the refit's items, the repair's parts or the upkeep's breakdown if
    ///     <paramref name="details" /> is set.
    /// </summary>
    public static string Event(Company company, TimelineEvent timelineEvent, bool details) => timelineEvent switch
    {
        JobCompletion { Job: RefitJob refit } => $"Refit of {company.Unit(refit.UnitId)} done" + (details ? $" ({UnitBay.Describe(refit.Change)})" : ""),
        JobCompletion { Job: RepairJob repair } => $"Repair of {company.Unit(repair.UnitId)} done" + (details ? $" ({string.Join(", ", repair.Parts)})" : ""),
        JobCompletion completion => $"Job on {company.Unit(completion.Job.UnitId)} done",
        UpkeepDue due => $"Upkeep due: {Scrip(due.Upkeep.Amount)}" + (details ? $" ({due.Upkeep.Breakdown})" : ""),
        _ => timelineEvent.ToString()
    };

    /// <summary>"completed", "time ran out", "unit lost" and so on.</summary>
    public static string Ending(ContractEnding ending) => ending switch
    {
        ContractEnding.Completed => "completed",
        ContractEnding.TimeLimitExpired => "time ran out",
        ContractEnding.ObjectiveFailed => "objective failed",
        ContractEnding.UnitLost => "unit lost",
        ContractEnding.Withdrawn => "withdrawn",
        _ => ending.ToString()
    };

    /// <summary>"completed", or "failed, " and the ending ("failed, time ran out").</summary>
    public static string Outcome(ContractEnding ending) =>
        ending == ContractEnding.Completed ? Ending(ending) : $"failed, {Ending(ending)}";

    /// <summary>"came back", "totaled, recovered as a wreck" or "totaled and lost".</summary>
    public static string Fate(UnitFateKind fate) => fate switch
    {
        UnitFateKind.Returned => "came back",
        UnitFateKind.Recovered => "totaled, recovered as a wreck",
        UnitFateKind.Lost => "totaled and lost",
        _ => fate.ToString()
    };

    /// <summary>"Ready", "In work until Month 1, day 6 (day 6)" or "Wreck: repair it to deploy".</summary>
    public static string State(UnitState state) => state.Readiness switch
    {
        UnitReadiness.InWork => $"In work until {Date(state.Job!.Completes)}",
        UnitReadiness.Wreck => "Wreck: repair it to deploy",
        _ => "Ready"
    };
}
