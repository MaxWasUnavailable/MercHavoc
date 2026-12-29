using System.Globalization;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;
using MercHavoc.Core.Units;
using MercHavoc.Damage.Core;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.UI;

/// <summary>How MercHavoc writes dates, amounts, timeline events, contract endings and unit states for the player.</summary>
internal static class MercText
{
    /// <summary>What a speed is in.</summary>
    public const string SpeedUnit = "km/h";

    /// <summary>"Day 37".</summary>
    public static string Day(CalendarDate date) => Formats.Day(date);

    /// <summary>"1,250 Scrip".</summary>
    public static string Scrip(int amount) => Formats.Scrip(amount);

    /// <summary>"+1,250" or "-300".</summary>
    public static string Signed(int amount) => Formats.Signed(amount);

    /// <summary>"1 day" or "3 days".</summary>
    public static string Days(int days) => Formats.Days(days);

    /// <summary><paramref name="phrase" /> marked so that a game text doesn't wrap inside it ("left arm 30%").</summary>
    public static string NoBreak(string phrase) => $"<nobr>{phrase}</nobr>";

    /// <summary>"today", "tomorrow" or "in 3 days".</summary>
    public static string DaysLeft(CalendarDate today, CalendarDate date) => Formats.DaysLeft(today, date);

    /// <summary>"today", "yesterday" or "3 days ago".</summary>
    public static string DaysAgo(CalendarDate today, CalendarDate date) => Formats.DaysAgo(today, date);

    /// <summary>
    ///     What happens at <paramref name="timelineEvent" />: "Refit of #1 Creaker done" with its items, "Repair of #1
    ///     Creaker done" with its parts, "Three Catapults installed", "Sensors repaired", "Upkeep due: 15,500 Scrip" with its breakdown, the
    ///     ledger's line and amount of an upkeep charged, or "Market Restock".
    /// </summary>
    public static string Event(Company company, TimelineEvent timelineEvent) => timelineEvent switch
    {
        JobCompletion { Job: RefitJob refit } => $"Refit of {company.Unit(refit.UnitId)} done ({UnitBay.Describe(refit.Change)})",
        JobCompletion { Job: RepairJob repair } => $"Repair of {company.Unit(repair.UnitId)} done ({string.Join(", ", repair.Parts.Select(SectionNames.Display))})",
        JobCompletion completion => $"Job on {company.Unit(completion.Job.UnitId)} done",
        InstallationDone { Entry: { } entry } => $"{entry.Label} installed",
        InstallationDone repair => $"{repair.Section.Label} repaired",
        UpkeepDue due => $"Upkeep due: {Scrip(due.Upkeep.Amount)} ({due.Upkeep.Breakdown})",
        UpkeepCharge { Entry: var charge } => $"{charge.Description} ({Signed(charge.Amount)})",
        MarketRestock => "Market Restock",
        _ => timelineEvent.ToString()
    };

    /// <summary>"All berths busy (1 of 1).": every berth of the base is taken.</summary>
    public static string BerthsTaken(Company company) => $"All berths busy ({Formats.Share(company.Base.Berths, company.Base.Berths)}).";

    /// <summary>"Refit #1", "Repair #1", the base's section, "Upkeep" or "Restock": <paramref name="timelineEvent" /> where there is little room.</summary>
    public static string EventName(TimelineEvent timelineEvent) => timelineEvent switch
    {
        JobCompletion { Job: RefitJob refit } => $"Refit #{refit.UnitId}",
        JobCompletion { Job: RepairJob repair } => $"Repair #{repair.UnitId}",
        JobCompletion completion => $"Job #{completion.Job.UnitId}",
        InstallationDone installation => installation.Section.Label,
        UpkeepDue or UpkeepCharge => "Upkeep",
        MarketRestock => "Restock",
        _ => timelineEvent.ToString()
    };

    /// <summary>"completed", "time ran out", "unit lost", "abandoned" and so on.</summary>
    public static string Ending(ContractEnding ending) => EndingText.Ending(ending);

    /// <summary>"completed", "abandoned", or "failed, " and the ending ("failed, time ran out").</summary>
    public static string Outcome(ContractEnding ending) => EndingText.Outcome(ending);

    /// <summary>"returned", "recovered as a wreck" or "lost".</summary>
    public static string Fate(UnitFateKind fate) => fate switch
    {
        UnitFateKind.Returned => "returned",
        UnitFateKind.Recovered => "recovered as a wreck",
        UnitFateKind.Lost => "lost",
        _ => fate.ToString()
    };

    /// <summary>"Returned", "Bailed out" or "Killed", with its tone.</summary>
    public static StatusLine Fate(PilotFateKind fate) => fate switch
    {
        PilotFateKind.Returned => new StatusLine("Returned", StatusTone.Good),
        PilotFateKind.BailedOut => new StatusLine("Bailed out", StatusTone.Warning),
        PilotFateKind.Killed => new StatusLine("Killed", StatusTone.Alert),
        _ => new StatusLine(fate.ToString())
    };

    /// <summary>"Returned", "Bailed out of #2 Pothole" or "Killed in #4 Tagalong", with its tone.</summary>
    public static StatusLine Fate(PilotFate pilot)
    {
        var fate = Fate(pilot.Fate);
        return pilot.Fate == PilotFateKind.Returned ? fate : fate with { Text = $"{fate.Text} {(pilot.Fate == PilotFateKind.Killed ? "in" : "of")} {pilot.Unit}" };
    }

    /// <summary>"92.6 km/h".</summary>
    public static string Speed(float speed) => $"{speed.ToString("0.0", CultureInfo.InvariantCulture)} {SpeedUnit}";

    /// <summary>"Ready", "In work until Day 6 (month 1)" or "Wreck".</summary>
    public static string State(UnitState state) => state.Readiness switch
    {
        UnitReadiness.InWork => $"In work until {Day(state.Job!.Completes)}",
        UnitReadiness.Wreck => "Wreck",
        _ => "Ready"
    };

    /// <summary>"Short 3,500 Scrip: bankrupt on Day 31 (month 2)", for an upkeep the funds don't cover.</summary>
    public static string Shortfall(int shortBy, CalendarDate due) => $"Short {Scrip(shortBy)}: bankrupt on {Day(due)}";
}
