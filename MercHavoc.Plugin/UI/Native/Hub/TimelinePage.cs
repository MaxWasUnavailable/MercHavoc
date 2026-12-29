using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The Hub tab's timeline: today's date, the month as a <see cref="TimelineTrack" />, the buttons that let time pass,
///     the events with what the last wait resolved first, and the funds against the next upkeep. Pressing an event on the
///     track or in the list only selects it, which changes the marks and the buttons in place, and a button of its own
///     waits until its day (<see cref="WaitChoice" />). A wait that reaches an upkeep the funds don't cover asks first:
///     its button turns to "Cancel", the others are off, and "Wait and Go Bankrupt" stands after them all. After a wait
///     the track's marker slides to the new day.
/// </summary>
internal sealed class TimelinePage : IHubPage
{
    /// <summary>The page's name among the hub's.</summary>
    public const string Name = "Timeline";

    private const float Spacing = 10f;
    private const float MaxTrackHeight = 270f;
    private const float WaitButtonWidth = 230f;
    private const float ConfirmButtonWidth = 260f;
    private const float MinRowHeight = 46f;
    private const float MaxRowHeight = 64f;
    private const float RowSpacing = 4f;
    private const float DayWidth = 100f;
    private const float DaysWidth = 140f;
    private const float SwatchSize = 18f;
    private const float TextSize = 20f;
    private const float FigureSize = 30f;

    private const float SlideSeconds = 0.6f;
    private const float MonthSlideSeconds = 0.9f;

    // The part of a slide into another month in which the marker moves; in the rest the old month fades out and the new one in.
    private const float MonthSlidePart = 0.7f;

    private static readonly Color JobColor = new(0.42f, 0.72f, 0.95f);
    private static readonly Color BaseColor = new(0.95f, 0.88f, 0.5f);
    private static readonly Color UpkeepColor = new(0.75f, 0.58f, 0.95f);

    private readonly WaitChoice _choice = new();
    private CalendarAdvance? _lastWait;

    // The day and the events ahead before a wait whose slide hasn't played.
    private (CalendarDate Date, IReadOnlyList<TimelineEvent> Events)? _slideFrom;

    public string Title => Name;

    public int Order => 10;

    public StatusLine? Status(Company company) => HubStatus.Timeline(company, EconomyRates.Upkeep);

    public void Build(PageContext context)
    {
        var slideFrom = _slideFrom;
        _slideFrom = null;
        var company = context.Company;
        if (context.Entered)
        {
            _choice.Clear();
            _lastWait = null;
        }

        // Days that passed otherwise leave the last wait behind.
        if (_lastWait?.To != company.Date)
            _lastWait = null;

        var column = NativeWidgets.Column(context.Root, Spacing);
        NativeWidgets.Header(column, MercText.Day(company.Date));
        if (EconomyRates.Upkeep is not { } upkeep)
        {
            NativeWidgets.Label(column, "Economy rates unavailable; see the log.", NativeWidgets.RefusalColor);
            return;
        }

        _choice.Refresh(company, upkeep);
        var passed = _lastWait?.Resolved() ?? [];
        var upcoming = company.Upcoming(upkeep);
        // Set once the parts it changes are made.
        Action<TimelineEvent> select = null!;

        var trackArea = NativeWidgets.Fill(column, "MercHavoc.TrackArea", Color.clear);
        var trackLayout = NativeWidgets.Layout(trackArea);
        var width = context.Root.rect.width;
        var track = new TimelineTrack(trackArea, width, company.Date,
            passed.Select(e => Entry(e, true)).Concat(upcoming.Select(e => Entry(e, false))).ToList(), pressed => select(pressed));
        trackLayout.minHeight = trackLayout.preferredHeight = track.MinHeight;
        var showWaits = BuildWaits(column, context, upkeep);
        NativeWidgets.SubHeader(column, "Events");
        var list = NativeWidgets.ScrollList(column, RowSpacing);
        BuildFunds(column, company, company.NextUpkeep(upkeep));

        NativeWidgets.LayOut(context.Root);
        var scroll = list.GetComponentInParent<ScrollRect>();
        var passedRows = BuildPassed(list, company, passed);
        var rows = BuildAhead(list, company, upcoming, pressed => select(pressed));
        var fittedHeight = 0f;
        Fit();
        ShowSelected();
        select = pressed => context.Change(() =>
        {
            _choice.Select(pressed);
            showWaits();
            ShowSelected();
            // A refusal line that went away leaves its height to the page.
            if (Mathf.Approximately(fittedHeight, context.Root.rect.height))
                return;
            NativeWidgets.LayOut(context.Root);
            Fit();
        });

        if (slideFrom is { } from && _lastWait != null)
            Slide(column, trackArea, track, width, trackLayout.preferredHeight, company.Date, from.Date, from.Events, passedRows);

        void ShowSelected()
        {
            track.Select(_choice.Selected);
            foreach (var (row, timelineEvent) in rows)
                NativeWidgets.MarkEntry(row, timelineEvent.Equals(_choice.Selected));
        }

        // The track and then the rows grow into the height the page has left.
        void Fit()
        {
            fittedHeight = context.Root.rect.height;
            var count = passedRows.Count + rows.Count;
            var height = trackLayout.preferredHeight + ((RectTransform)scroll.transform).rect.height;
            var trackHeight = Mathf.Max(track.MinHeight, Mathf.Min(MaxTrackHeight, height - count * (MinRowHeight + RowSpacing)));
            var rowHeight = Mathf.Clamp((height - trackHeight) / count - RowSpacing, MinRowHeight, MaxRowHeight);
            trackLayout.minHeight = trackLayout.preferredHeight = trackHeight;
            track.Arrange(trackHeight);
            foreach (Transform row in list)
            {
                var layout = NativeWidgets.Layout(row);
                layout.minHeight = layout.preferredHeight = rowHeight;
            }
        }
    }

    // The buttons that let time pass and, with an event after the next one's day selected, its name and the button that
    // waits for it. Returns what shows the choice as it is.
    private Action BuildWaits(Transform column, PageContext context, UpkeepRates upkeep)
    {
        var company = context.Company;
        // Set once every part is made.
        Action<WaitKind> press = null!;
        var row = NativeWidgets.Row(column, 16f, false);
        row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        var next = WaitButton(WaitKind.NextEvent);
        var day = WaitButton(WaitKind.OneDay);
        var rule = NativeWidgets.Layout(NativeWidgets.Fill(row, "MercHavoc.Rule", NativeWidgets.RuleColor));
        rule.minWidth = rule.preferredWidth = 2f;
        rule.minHeight = rule.preferredHeight = 28f;
        var swatch = Swatch(row, Color.clear);
        var name = NativeWidgets.Label(row, "");
        Line(name, TextSize);
        var until = WaitButton(WaitKind.SelectedEvent);
        // After every wait button, so pressing one twice never confirms.
        var confirm = NativeWidgets.Button(row, "Wait and Go Bankrupt", () => context.Run(() => Wait(company, _choice.Confirm(company, upkeep), upkeep)));
        NativeWidgets.Layout(confirm).preferredWidth = ConfirmButtonWidth;
        press = kind =>
        {
            if (_choice.Asked == kind)
                _choice.Cancel();
            else if (_choice.Request(company, kind, upkeep) is { } days)
            {
                context.Run(() => Wait(company, days, upkeep));
                return;
            }

            context.Change(Show);
        };
        Show();
        return Show;

        Button WaitButton(WaitKind kind)
        {
            var button = NativeWidgets.Button(row, "", () => press(kind));
            NativeWidgets.Layout(button).preferredWidth = WaitButtonWidth;
            return button;
        }

        void Show()
        {
            // Waiting for an event on the next event's day is what the first button does.
            var selected = _choice.IsPastNextEvent(company, upkeep) ? _choice.Selected : null;
            foreach (var part in new Component[] { rule, swatch, name, until })
                part.gameObject.SetActive(selected != null);
            ShowWait(next, WaitKind.NextEvent);
            ShowWait(day, WaitKind.OneDay);
            if (selected != null)
            {
                swatch.color = ColorOf(selected);
                name.text = MercText.EventName(selected);
                ShowWait(until, WaitKind.SelectedEvent);
            }

            confirm.gameObject.SetActive(_choice.Asked != null);
        }

        void ShowWait(Button button, WaitKind kind)
        {
            var asked = _choice.Asked == kind;
            NativeWidgets.SetLabel(button, asked ? "Cancel"
                : kind == WaitKind.OneDay ? "Wait 1 Day"
                : $"Wait Until {MercText.Day(_choice.Until(company, kind, upkeep))}");
            button.interactable = asked || (_choice.Asked == null && !company.HasEnded);
        }
    }

    private void Wait(Company company, int days, UpkeepRates upkeep)
    {
        var before = (company.Date, company.Upcoming(upkeep));
        _lastWait = ActiveOutfit.Wait(days);
        _slideFrom = before;
    }

    // The rows of the events that have passed, with their dates.
    private static IReadOnlyList<(CanvasGroup Row, CalendarDate Date)> BuildPassed(Transform list, Company company, IReadOnlyList<TimelineEvent> passed)
    {
        var rows = new List<(CanvasGroup, CalendarDate)>();
        foreach (var timelineEvent in passed)
        {
            var row = NativeWidgets.Row(list, 0f, false);
            FillRow(row, NativeWidgets.Label(row, MercText.Event(company, timelineEvent)), timelineEvent, MercText.DaysAgo(company.Date, timelineEvent.Date));
            var group = row.gameObject.AddComponent<CanvasGroup>();
            group.alpha = TimelineTrack.AlphaAt(timelineEvent.Date, company.Date.Day);
            rows.Add((group, timelineEvent.Date));
        }

        return rows;
    }

    // The rows of the events ahead, which can be pressed.
    private static IReadOnlyList<(Button Row, TimelineEvent Event)> BuildAhead(Transform list, Company company, IReadOnlyList<TimelineEvent> upcoming,
        Action<TimelineEvent> select) =>
        upcoming.Select(timelineEvent => (NativeWidgets.BareButton(list, MercText.Event(company, timelineEvent), () => select(timelineEvent), (button, text) =>
        {
            button.gameObject.AddComponent<HorizontalLayoutGroup>();
            FillRow(button.transform, text, timelineEvent, MercText.DaysLeft(company.Date, timelineEvent.Date));
            NativeWidgets.MarkEntry(button, false);
        }), timelineEvent)).ToList();

    // The kind's colour, the day, the days to or since it, and what happens in the rest of the row.
    private static void FillRow(Transform row, TMP_Text text, TimelineEvent timelineEvent, string days)
    {
        var group = row.GetComponent<HorizontalLayoutGroup>();
        group.padding = new RectOffset(16, 16, 0, 0);
        group.spacing = 16f;
        group.childAlignment = TextAnchor.MiddleLeft;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = group.childForceExpandHeight = false;

        Swatch(row, ColorOf(timelineEvent));
        Cell(MercText.Day(timelineEvent.Date), DayWidth, Color.white);
        Cell(days, DaysWidth, NativeWidgets.MutedColor);
        text.transform.SetAsLastSibling();
        text.color = Color.white;
        Line(text, TextSize);
        var rest = NativeWidgets.Layout(text);
        rest.preferredWidth = 0f;
        rest.flexibleWidth = 1f;

        void Cell(string value, float width, Color color)
        {
            var label = NativeWidgets.Label(row, value, color);
            Line(label, TextSize);
            var cell = NativeWidgets.Layout(label);
            cell.minWidth = cell.preferredWidth = width;
        }
    }

    private static Image Swatch(Transform row, Color color)
    {
        var swatch = NativeWidgets.Fill(row, "MercHavoc.Kind", color).GetComponent<Image>();
        var layout = NativeWidgets.Layout(swatch);
        layout.minWidth = layout.preferredWidth = layout.minHeight = layout.preferredHeight = SwatchSize;
        return swatch;
    }

    private static void Line(TMP_Text text, float size)
    {
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    // The funds, the next upkeep and what is left or missing after it, side by side under a rule.
    private static void BuildFunds(Transform column, Company company, UpkeepForecast next)
    {
        var rule = NativeWidgets.Layout(NativeWidgets.Fill(column, "MercHavoc.Rule", NativeWidgets.RuleColor));
        rule.minHeight = rule.preferredHeight = 2f;
        var row = NativeWidgets.Row(column, 24f);
        Figure(row, "Funds", MercText.Scrip(company.Funds), company.Funds < 0 ? NativeWidgets.RefusalColor : null);
        Figure(row, $"Upkeep on {MercText.Day(next.Due)}", MercText.Scrip(next.Amount), null);
        if (next.WouldBankrupt)
            Figure(row, "Short", MercText.Scrip(-next.FundsAfter), NativeWidgets.RefusalColor);
        else
            Figure(row, "After Upkeep", MercText.Scrip(next.FundsAfter), null);
    }

    private static void Figure(Transform row, string caption, string value, Color? color)
    {
        var pane = HubRows.Pane(row, 1f);
        Line(NativeWidgets.Label(pane, caption, color ?? NativeWidgets.MutedColor), TextSize);
        Line(NativeWidgets.Label(pane, value, color), FigureSize);
    }

    // Slides the marker from the day before the wait to today. Into another month it runs to the end of the old one,
    // which then gives way to the new.
    private static void Slide(Component page, RectTransform area, TimelineTrack track, float width, float height, CalendarDate to,
        CalendarDate from, IReadOnlyList<TimelineEvent> before, IReadOnlyList<(CanvasGroup Row, CalendarDate Date)> passedRows)
    {
        if (from.Month == to.Month)
        {
            UiAnimation.Play(page.gameObject, SlideSeconds, shown => ShowDay(track, shown)).SkipOnClick();
            return;
        }

        // The old month lies over the new one and takes the presses meant for what it shows.
        var cover = NativeWidgets.Fill(area, "MercHavoc.OldMonth", Color.clear);
        cover.GetComponent<Image>().raycastTarget = true;
        var old = new TimelineTrack(cover, width, from, before.Select(e => Entry(e, e.Date.Day <= to.Day)).ToList(), null);
        old.Arrange(height);
        UiAnimation.Play(page.gameObject, MonthSlideSeconds, shown =>
        {
            ShowDay(old, Mathf.Clamp01(shown / MonthSlidePart));
            var faded = Mathf.InverseLerp(MonthSlidePart, 1f, shown);
            // One after the other, as their day numbers would run into each other.
            old.Group.alpha = 1f - 2f * faded;
            track.Group.alpha = 2f * faded - 1f;
            if (shown >= 1f)
                Object.Destroy(cover.gameObject);
        }).SkipOnClick();

        void ShowDay(TimelineTrack shownTrack, float shown)
        {
            var day = Mathf.Lerp(from.Day, to.Day, shown);
            shownTrack.Show(day);
            foreach (var (row, date) in passedRows)
                row.alpha = TimelineTrack.AlphaAt(date, day);
        }
    }

    private static Color ColorOf(TimelineEvent timelineEvent) => timelineEvent switch
    {
        UpkeepDue or UpkeepCharge => UpkeepColor,
        MarketRestock => HubRows.IncomeColor,
        InstallationDone => BaseColor,
        _ => JobColor
    };

    private static TimelineTrack.Entry Entry(TimelineEvent timelineEvent, bool passed) =>
        new(timelineEvent, MercText.EventName(timelineEvent), ColorOf(timelineEvent), passed);
}
