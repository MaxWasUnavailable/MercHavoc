using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's timeline: today's date, a warning when the funds don't cover the next upkeep, "Wait until next
///     event" with the next event and what the last wait resolved, and the events ahead with their day, days left and
///     description.
/// </summary>
internal sealed class TimelinePage : IHubPage
{
    private const float WaitButtonWidth = 360f;
    private const float DayWidth = 110f;
    private const float DaysLeftWidth = 150f;

    private string? _lastWait;

    public string Title => "Timeline";

    public int Order => 10;

    public void Build(PageContext context)
    {
        if (context.Entered)
            _lastWait = null;

        var company = context.Company;
        var column = NativeWidgets.Column(context.Root);
        NativeWidgets.Header(column, $"Today: {HubText.Date(company.Date)}");
        if (EconomyRates.Upkeep is not { } upkeep)
        {
            NativeWidgets.Label(column, "The timeline is unknown: the economy rates are unavailable; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        var upcoming = company.Upcoming(upkeep);
        if (upcoming.OfType<UpkeepDue>().FirstOrDefault() is { Upkeep.WouldBankrupt: true } due)
            NativeWidgets.Label(column, $"The funds don't cover the upkeep of {HubText.Scrip(due.Upkeep.Amount)} due {HubText.DaysLeft(company.Date, due.Date)}: " +
                                        $"the outfit goes bankrupt on day {due.Date.Day} unless it earns {HubText.Scrip(-due.Upkeep.FundsAfter)} first.",
                NativeWidgets.RefusalColor);

        var wait = NativeWidgets.Row(column, 16f, false);
        NativeWidgets.Layout(NativeWidgets.Button(wait, "Wait until next event", () => context.Run(() => _lastWait = Describe(company, ActiveOutfit.WaitUntilNextEvent()))))
            .preferredWidth = WaitButtonWidth;
        wait.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        var next = NativeWidgets.Label(wait, $"Next: {HubText.Event(company, upcoming[0], false)}, {HubText.DaysLeft(company.Date, upcoming[0].Date)}");
        NativeWidgets.Layout(next).flexibleWidth = 1f;
        if (_lastWait != null)
            NativeWidgets.Label(column, _lastWait, NativeWidgets.MutedColor);

        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.SubHeader(column, "Upcoming");
        foreach (var timelineEvent in upcoming)
            HubRows.Line(column, HubText.Event(company, timelineEvent, true), null,
                new HubRows.Cell($"Day {timelineEvent.Date.Day}", DayWidth, NativeWidgets.MutedColor),
                new HubRows.Cell(HubText.DaysLeft(company.Date, timelineEvent.Date), DaysLeftWidth, NativeWidgets.MutedColor));
    }

    // "Waited until Month 1, day 3 (day 3): Refit of #1 Creaker done." for the events the wait resolved.
    private static string Describe(Company company, CalendarAdvance advance)
    {
        var happened = new List<string>();
        happened.AddRange(advance.Completed.Select(job => HubText.Event(company, new JobCompletion(job), false)));
        happened.AddRange(advance.Charges.Select(charge => $"{charge.Description} ({HubText.Signed(charge.Amount)})"));
        return $"Waited until {HubText.Date(advance.To)}: {string.Join("; ", happened)}.";
    }
}
