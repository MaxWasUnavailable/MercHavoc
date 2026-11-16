using System.Globalization;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>How the hub writes dates and amounts.</summary>
internal static class HubText
{
    /// <summary>"Month 2, day 7 (day 37)".</summary>
    public static string Date(CalendarDate date) => $"Month {date.Month}, day {date.DayOfMonth} (day {date.Day})";

    /// <summary>"1,250 Scrip".</summary>
    public static string Scrip(int amount) => $"{amount.ToString("N0", CultureInfo.InvariantCulture)} Scrip";

    /// <summary>"+1,250" or "-300".</summary>
    public static string Signed(int amount) => amount.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);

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
}
