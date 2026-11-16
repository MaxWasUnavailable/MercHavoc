using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's timeline: today's date, a warning when the funds don't cover the next upkeep, "Wait until next
///     event" with the next event and what the last wait resolved, and the events ahead with their day, days left and
///     description. A wait that reaches an upkeep the funds don't cover asks first: the button gives way to "Cancel" and
///     "Wait and go bankrupt" beside the upkeep that ends the outfit.
/// </summary>
internal sealed class TimelinePage : IHubPage
{
    private const float WaitButtonWidth = 360f;
    private const float ConfirmButtonWidth = 240f;
    private const float DayWidth = 110f;
    private const float DaysLeftWidth = 150f;

    private string? _lastWait;
    private bool _confirming;

    public string Title => "Timeline";

    public int Order => 10;

    public void Build(PageContext context)
    {
        if (context.Entered)
        {
            _lastWait = null;
            _confirming = false;
        }

        var company = context.Company;
        var column = NativeWidgets.Column(context.Root);
        NativeWidgets.Header(column, $"Today: {MercText.Date(company.Date)}");
        if (EconomyRates.Upkeep is not { } upkeep)
        {
            NativeWidgets.Label(column, "The timeline is unknown: the economy rates are unavailable; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        var upcoming = company.Upcoming(upkeep);
        if (upcoming.OfType<UpkeepDue>().FirstOrDefault() is { Upkeep.WouldBankrupt: true } due)
            NativeWidgets.Label(column, $"The funds don't cover the upkeep of {MercText.Scrip(due.Upkeep.Amount)} due {MercText.DaysLeft(company.Date, due.Date)}: " +
                                        $"the outfit goes bankrupt on {MercText.Date(due.Date)} unless it earns {MercText.Scrip(-due.Upkeep.FundsAfter)} first.",
                NativeWidgets.RefusalColor);

        var bankrupting = company.BankruptingUpkeep(company.DaysUntilNextEvent(upkeep), upkeep);
        _confirming &= bankrupting != null;
        var wait = NativeWidgets.Row(column, 16f, false);
        wait.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        TMP_Text line;
        if (_confirming)
        {
            // Cancel takes the wait button's place, so a second click there doesn't confirm.
            NativeWidgets.Layout(NativeWidgets.Button(wait, "Cancel", () =>
            {
                _confirming = false;
                context.Rebuild();
            })).preferredWidth = ConfirmButtonWidth;
            NativeWidgets.Layout(NativeWidgets.Button(wait, "Wait and go bankrupt", () => context.Run(() =>
            {
                _confirming = false;
                Wait(context);
            }))).preferredWidth = ConfirmButtonWidth;
            line = NativeWidgets.Label(wait, $"The upkeep of {MercText.Scrip(bankrupting!.Amount)} on {MercText.Date(bankrupting.Due)} will bankrupt the outfit. Wait anyway?",
                NativeWidgets.RefusalColor);
        }
        else
        {
            NativeWidgets.Layout(NativeWidgets.Button(wait, "Wait until next event", () =>
            {
                if (bankrupting == null)
                {
                    context.Run(() => Wait(context));
                    return;
                }

                _confirming = true;
                context.Rebuild();
            })).preferredWidth = WaitButtonWidth;
            line = NativeWidgets.Label(wait, $"Next: {MercText.Event(company, upcoming[0], false)}, {MercText.DaysLeft(company.Date, upcoming[0].Date)}");
        }

        NativeWidgets.Layout(line).flexibleWidth = 1f;
        if (_lastWait != null)
            NativeWidgets.Label(column, _lastWait, NativeWidgets.MutedColor);

        NativeWidgets.Spacer(column, 8f);
        NativeWidgets.SubHeader(column, "Upcoming");
        foreach (var timelineEvent in upcoming)
            HubRows.Line(column, MercText.Event(company, timelineEvent, true), null,
                new HubRows.Cell(MercText.Day(timelineEvent.Date), DayWidth, NativeWidgets.MutedColor),
                new HubRows.Cell(MercText.DaysLeft(company.Date, timelineEvent.Date), DaysLeftWidth, NativeWidgets.MutedColor));
    }

    private void Wait(PageContext context) => _lastWait = Describe(context.Company, ActiveOutfit.WaitUntilNextEvent());

    // "Waited until Day 3 (month 1): Refit of #1 Creaker done." for the events the wait resolved.
    private static string Describe(Company company, CalendarAdvance advance)
    {
        var happened = new List<string>();
        happened.AddRange(advance.Completed.Select(job => MercText.Event(company, new JobCompletion(job), false)));
        happened.AddRange(advance.Charges.Select(charge => $"{charge.Description} ({MercText.Signed(charge.Amount)})"));
        return $"Waited until {MercText.Date(advance.To)}: {string.Join("; ", happened)}.";
    }
}
