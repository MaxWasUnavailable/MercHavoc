using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Outfits;

/// <summary>How a figure reads to the player.</summary>
public enum StatusTone
{
    /// <summary>Nothing to point out.</summary>
    Normal,

    /// <summary>Comfortable, such as funds that cover the next two upkeeps.</summary>
    Good,

    /// <summary>Needs attention, such as an event within <see cref="OutfitStatus.SoonDays" /> or funds that cover only the next upkeep.</summary>
    Warning,

    /// <summary>Trouble, such as an upkeep that isn't covered or a bankrupt outfit.</summary>
    Alert
}

/// <summary>A figure of the outfit's status: a value over a caption that names or qualifies it, each with a tone.</summary>
public sealed record StatusField(string Value, string Caption, StatusTone ValueTone = StatusTone.Normal, StatusTone CaptionTone = StatusTone.Normal);

/// <summary>
///     The outfit's status at a glance: the date (or how the outfit ended), the funds toned by how many upkeeps they
///     cover, the next upkeep with its countdown, and the next job or installation if it completes before that upkeep.
/// </summary>
/// <param name="Date">"Day 5" over "Month 1", or "Bankrupt" or "Retired" over the day it ended.</param>
/// <param name="Funds">The funds over "Scrip".</param>
/// <param name="Upkeep">The next upkeep's amount over its countdown, or null for an ended outfit or without upkeep rates.</param>
/// <param name="NextJob">
///     The unit of the next job over what completes and when, or what is installed next in the base over when; null when the
///     upkeep comes first.
/// </param>
public sealed record OutfitStatus(StatusField Date, StatusField Funds, StatusField? Upkeep, StatusField? NextJob)
{
    /// <summary>An event at most this many days ahead is close.</summary>
    public const int SoonDays = 3;

    /// <summary>The status of <paramref name="company" />, with its upkeep at <paramref name="upkeep" /> rates when known.</summary>
    public static OutfitStatus Of(Company company, UpkeepRates? upkeep)
    {
        if (company.End is { } end)
        {
            var bankrupt = end.Reason == OutfitEndReason.Bankrupt;
            return new OutfitStatus(
                new StatusField(bankrupt ? "Bankrupt" : "Retired", Formats.Date(end.Date), bankrupt ? StatusTone.Alert : StatusTone.Normal),
                FundsField(company.Funds, company.Funds < 0 ? StatusTone.Alert : StatusTone.Normal),
                null,
                null);
        }

        var date = new StatusField(Formats.Day(company.Date), $"Month {company.Date.Month}");
        if (upkeep == null)
            return new OutfitStatus(date, FundsField(company.Funds, StatusTone.Normal), null, null);

        var next = company.NextUpkeep(upkeep);
        var cover = next.WouldBankrupt ? StatusTone.Alert : next.FundsAfter < next.Amount ? StatusTone.Warning : StatusTone.Good;
        var upkeepCaption = next.WouldBankrupt ? StatusTone.Alert : Countdown(company.Date, next.Due);
        var job = company.Upcoming(upkeep)[0] switch
        {
            JobCompletion { Job: var scheduled } done => JobField(company.Unit(scheduled.UnitId).ToString(), $"{JobName(scheduled)} done", done.Date),
            InstallationDone { Entry: null } done => JobField(done.Section.Label, "Repaired", done.Date),
            InstallationDone done => JobField(done.Entry.Label, "Installed", done.Date),
            _ => null
        };
        return new OutfitStatus(
            date,
            FundsField(company.Funds, cover),
            new StatusField(Formats.Amount(next.Amount), $"Upkeep {Formats.DaysLeft(company.Date, next.Due)}", next.WouldBankrupt ? StatusTone.Alert : StatusTone.Normal,
                upkeepCaption),
            job);

        StatusField JobField(string what, string done, CalendarDate date) =>
            new(what, $"{done} {Formats.DaysLeft(company.Date, date)}", CaptionTone: Countdown(company.Date, date));
    }

    private static StatusField FundsField(int funds, StatusTone tone) => new(Formats.Amount(funds), "Scrip", tone);

    private static StatusTone Countdown(CalendarDate today, CalendarDate date) => date.Day - today.Day <= SoonDays ? StatusTone.Warning : StatusTone.Normal;

    private static string JobName(ScheduledJob job) => job switch
    {
        RefitJob => "Refit",
        RepairJob => "Repair",
        _ => "Job"
    };
}
