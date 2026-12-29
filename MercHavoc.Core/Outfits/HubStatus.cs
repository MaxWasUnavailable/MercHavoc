using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Text;

namespace MercHavoc.Core.Outfits;

/// <summary>A short line on how something stands, with its tone.</summary>
public sealed record StatusLine(string Text, StatusTone Tone = StatusTone.Normal);

/// <summary>
///     The status line of each of the Hub's pages. An ended outfit has only the overview's; null where there is nothing
///     to say.
/// </summary>
public static class HubStatus
{
    /// <summary>"Next: day 6", the day of the next of the <see cref="Company.Upcoming" /> events at <paramref name="upkeep" /> rates.</summary>
    public static StatusLine? Timeline(Company company, UpkeepRates? upkeep) =>
        company.End != null || upkeep == null ? null : new StatusLine($"Next: {Formats.Day(company.Upcoming(upkeep)[0].Date)}");

    /// <summary>"5,650 Scrip short" as an alert when the funds don't cover the next upkeep, else the funds.</summary>
    public static StatusLine Overview(Company company, UpkeepRates? upkeep) =>
        company.End == null && upkeep != null && company.NextUpkeep(upkeep) is { WouldBankrupt: true } next
            ? new StatusLine($"{Formats.Scrip(-next.FundsAfter)} short", StatusTone.Alert)
            : new StatusLine(Formats.Scrip(company.Funds), company.Funds < 0 ? StatusTone.Alert : StatusTone.Normal);

    /// <summary>"Restock in 5 days", or null while the stock has never been drawn.</summary>
    public static StatusLine? Market(Company company) =>
        company.End == null && company.Market.NextRestock(company.Date) is { } restock
            ? new StatusLine($"Restock {Formats.DaysLeft(company.Date, restock)}")
            : null;

    /// <summary>"2 skill points" to spend, as a warning, else "3 for hire", or null while there is neither.</summary>
    public static StatusLine? Pilots(Company company)
    {
        if (company.End != null)
            return null;
        if (company.Pilots.Pilots.Sum(pilot => pilot.SkillPoints) is var points and > 0)
            return new StatusLine(Formats.Count(points, "skill point"), StatusTone.Warning);
        return company.Pilots.Hiring.Candidates.Count is var candidates and > 0 ? new StatusLine($"{candidates} for hire") : null;
    }

    /// <summary>"Catapults in 3 days", the section whose installation or repair is done next, or null while none is in work.</summary>
    public static StatusLine? Base(Company company) =>
        company.End == null && company.Base.Upcoming.FirstOrDefault() is { } next
            ? new StatusLine($"{next.Section.Label} {Formats.DaysLeft(company.Date, next.Date)}")
            : null;
}
