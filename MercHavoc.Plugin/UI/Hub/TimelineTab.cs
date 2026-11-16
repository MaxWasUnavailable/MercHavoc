using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using UnityEngine;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>
///     The hub's timeline: the events ahead with their dates and days left (jobs completing, the next upkeep), and a
///     "Wait until next event" action that lets days pass up to the first of them, with a warning above it when the
///     funds don't cover the next upkeep.
/// </summary>
internal sealed class TimelineTab : IHubTab
{
    private string? _lastWait;

    public string Title => "Timeline";

    public int Order => 50;

    public void Draw(HubContext context)
    {
        var company = context.Company;
        var style = context.Style;
        var upkeep = EconomyRates.Upkeep;
        if (upkeep == null)
        {
            GUILayout.Label("The timeline is unknown: the economy rates are unavailable; see the log.", style.Error);
            return;
        }

        var upcoming = company.Upcoming(upkeep);
        GUILayout.Label($"Today: {HubText.Date(company.Date)}", style.Heading);
        if (upcoming.OfType<UpkeepDue>().FirstOrDefault() is { Upkeep.WouldBankrupt: true } due)
            GUILayout.Label($"The funds don't cover the upkeep of {HubText.Scrip(due.Upkeep.Amount)} due {HubText.DaysLeft(company.Date, due.Date)}: " +
                            $"the outfit goes bankrupt on day {due.Date.Day} unless it earns {HubText.Scrip(-due.Upkeep.FundsAfter)} first.", style.Error);
        GUILayout.BeginHorizontal();
        if (MenuButton.Draw("Wait until next event", style.Button, GUILayout.Width(280), GUILayout.Height(40)))
            context.Run(() => _lastWait = Describe(company, ActiveOutfit.WaitUntilNextEvent()));
        GUILayout.Space(16);
        GUILayout.Label($"{HubText.Event(company, upcoming[0], false)}, {HubText.DaysLeft(company.Date, upcoming[0].Date)}", style.Inline,
            GUILayout.Height(40));
        GUILayout.EndHorizontal();
        if (_lastWait != null)
            GUILayout.Label(_lastWait, style.Note);

        GUILayout.Space(12);
        GUILayout.Label("Upcoming", style.Heading);
        foreach (var timelineEvent in upcoming)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Day {timelineEvent.Date.Day}", style.Note, GUILayout.Width(90));
            GUILayout.Label(HubText.DaysLeft(company.Date, timelineEvent.Date), style.Note, GUILayout.Width(120));
            GUILayout.Space(16);
            GUILayout.Label(HubText.Event(company, timelineEvent, true), style.Label);
            GUILayout.EndHorizontal();
        }
    }

    // "Waited until day 3: Refit of #1 Creaker done." for the events the wait resolved.
    private static string Describe(Company company, CalendarAdvance advance)
    {
        var happened = new List<string>();
        happened.AddRange(advance.Completed.Select(job => HubText.Event(company, new JobCompletion(job), false)));
        happened.AddRange(advance.Charges.Select(charge => $"{charge.Description} ({HubText.Signed(charge.Amount)})"));
        return $"Waited until {HubText.Date(advance.To)}: {string.Join("; ", happened)}.";
    }
}
