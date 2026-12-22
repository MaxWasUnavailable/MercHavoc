using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The month as a track (<see cref="MonthTrack" />): a column per day over its number, a marker for today, and each
///     event as a square in its kind's colour in its day's column with its name beside it, on lanes that keep the names
///     apart. Events after the last day share a column at the right end, with their day before their name. It fills its
///     area; <see cref="Arrange" /> spreads the lanes over the area's height once that is set.
/// </summary>
internal sealed class TimelineTrack
{
    private const float PassedAlpha = 0.55f;
    private const int MinLanes = 3;
    private const float MinLaneHeight = 32f;
    private const float MaxLaneHeight = 56f;
    private const float AxisHeight = 32f;
    private const float ElapsedHeight = 4f;
    private const float SeparatorWidth = 1f;
    private const float MonthRuleWidth = 2f;
    private const float SquareSize = 18f;
    private const float NameGap = 8f;
    private const float NameSize = 20f;
    private const float NumberSize = 18f;
    private const string UnderlineName = "MercHavoc.Underline";
    private const float UnderlineHeight = 3f;

    // Names stand right of their square up to this column, and left of it from there on, where they would leave the track.
    private const int LastNamedRight = 22;

    private static readonly Color BackColor = new(1f, 1f, 1f, 0.03f);
    private static readonly Color SeparatorColor = new(1f, 1f, 1f, 0.07f);
    private static readonly Color MonthRuleColor = new(1f, 1f, 1f, 0.25f);
    private static readonly Color TodayColor = new(1f, 1f, 1f, 0.14f);
    private static readonly Color ElapsedColor = new(1f, 1f, 1f, 0.6f);
    private static readonly Color SelectedDayColor = new(0.96f, 0.64f, 0.13f, 0.12f);
    private static readonly Color CapTextColor = new(0.05f, 0.05f, 0.08f);

    private readonly MonthTrack _month;
    private readonly float _columnWidth;
    private readonly List<(CanvasGroup Group, CalendarDate Date)> _passing = [];
    private readonly List<(RectTransform Widget, float From, float To)> _events = [];
    private readonly List<(Button Widget, TimelineEvent Event)> _pressable = [];
    private readonly IReadOnlyList<int> _lanes;
    private readonly RectTransform _selectedDay;
    private RectTransform _today = null!;
    private RectTransform _elapsed = null!;
    private TMP_Text _cap = null!;

    /// <summary>
    ///     Builds the track of <paramref name="today" />'s month over <paramref name="area" />, <paramref name="width" />
    ///     wide; pressing an event that hasn't passed runs <paramref name="select" />, without which none can be pressed.
    /// </summary>
    public TimelineTrack(RectTransform area, float width, CalendarDate today, IReadOnlyList<Entry> entries, Action<TimelineEvent>? select)
    {
        _month = new MonthTrack(today);
        var columns = entries.Any(entry => _month.ColumnOf(entry.Event.Date) == MonthTrack.Days) ? MonthTrack.Days + 1 : MonthTrack.Days;
        _columnWidth = width / columns;

        var root = NativeWidgets.Fill(area, "MercHavoc.MonthTrack", BackColor);
        Group = root.gameObject.AddComponent<CanvasGroup>();
        BuildDays(root, columns);
        _selectedDay = NativeWidgets.Fill(root, "MercHavoc.SelectedDay", SelectedDayColor);
        _selectedDay.gameObject.SetActive(false);
        BuildToday(root);
        foreach (var entry in entries)
            BuildEvent(root, entry, select);
        _lanes = MonthTrack.Lanes(_events.Select(e => (e.From, e.To)));
        Show(today.Day);
    }

    /// <summary>The whole track's opacity.</summary>
    public CanvasGroup Group { get; }

    /// <summary>The least height in which the names can be read.</summary>
    public float MinHeight => AxisHeight + ElapsedHeight + LaneCount * MinLaneHeight;

    private int LaneCount => Mathf.Max(MinLanes, _lanes.DefaultIfEmpty(0).Max() + 1);

    /// <summary>Places the events for a track <paramref name="height" /> high.</summary>
    public void Arrange(float height)
    {
        var lane = Mathf.Min((height - AxisHeight - ElapsedHeight) / LaneCount, MaxLaneHeight);
        for (var i = 0; i < _events.Count; i++)
            Place(_events[i].Widget, _events[i].From, AxisHeight + ElapsedHeight + _lanes[i] * lane + 1f, _events[i].To - _events[i].From, lane - 2f);
    }

    /// <summary>Marks <paramref name="selected" /> and its day as the selected ones, or nothing for null.</summary>
    public void Select(TimelineEvent? selected)
    {
        foreach (var (widget, timelineEvent) in _pressable)
        {
            var marked = timelineEvent.Equals(selected);
            (marked ? ButtonStyle.SelectedEntry : ButtonStyle.Entry).Apply(widget);
            widget.transform.Find(UnderlineName).gameObject.SetActive(marked);
        }

        var column = selected == null ? null : _month.ColumnOf(selected.Date);
        _selectedDay.gameObject.SetActive(column != null);
        if (column is { } shown)
            Upright(_selectedDay, shown * _columnWidth, _columnWidth, AxisHeight);
    }

    /// <summary>
    ///     Shows the track as of the point <paramref name="day" /> in time, counted as days are and kept within the track:
    ///     today's marker there, and each event that has passed dimming as the marker reaches it.
    /// </summary>
    public void Show(float day)
    {
        var shown = Mathf.Clamp(day, _month.First.Day, _month.Last.Day);
        var x = (shown - _month.First.Day) * _columnWidth;
        _today.anchoredPosition = new Vector2(x, 0f);
        _elapsed.sizeDelta = new Vector2(x, ElapsedHeight);
        _cap.text = Mathf.RoundToInt(shown).ToString();
        foreach (var (group, date) in _passing)
            group.alpha = AlphaAt(date, day);
    }

    /// <summary>The opacity at the point <paramref name="day" /> of an event of <paramref name="date" /> that has passed since: it dims over the day before it.</summary>
    public static float AlphaAt(CalendarDate date, float day) => Mathf.Lerp(1f, PassedAlpha, day - date.Day + 1f);

    private void BuildDays(RectTransform root, int columns)
    {
        for (var column = 1; column < columns; column++)
        {
            var monthEnds = column == MonthTrack.Days - 1;
            var width = monthEnds ? MonthRuleWidth : SeparatorWidth;
            Upright(NativeWidgets.Fill(root, "MercHavoc.Separator", monthEnds ? MonthRuleColor : SeparatorColor), column * _columnWidth - width / 2f, width);
        }

        for (var column = 0; column < columns; column++)
        {
            var day = _month.First.Day + column;
            Number(root, column == MonthTrack.Days ? $"{day}+" : day.ToString(), NativeWidgets.MutedColor, column * _columnWidth);
        }

        Place(NativeWidgets.Fill(root, "MercHavoc.Axis", SeparatorColor), 0f, AxisHeight, columns * _columnWidth, ElapsedHeight);
        _elapsed = NativeWidgets.Fill(root, "MercHavoc.Elapsed", ElapsedColor);
        Place(_elapsed, 0f, AxisHeight, 0f, ElapsedHeight);
    }

    private void BuildToday(RectTransform root)
    {
        _today = NativeWidgets.Fill(root, "MercHavoc.Today", TodayColor);
        Upright(_today, 0f, _columnWidth);
        Place(NativeWidgets.Fill(_today, "MercHavoc.TodayCap", Color.white), 0f, 0f, _columnWidth, AxisHeight);
        _cap = Number(_today, "", CapTextColor, 0f);
    }

    private TMP_Text Number(Transform parent, string text, Color color, float x)
    {
        var number = NativeWidgets.Label(parent, text, color);
        number.fontSize = NumberSize;
        number.alignment = TextAlignmentOptions.Center;
        number.textWrappingMode = TextWrappingModes.NoWrap;
        Place(number.rectTransform, x, 0f, _columnWidth, AxisHeight);
        return number;
    }

    // The event's square in the middle of its column with its name on one side; its lane is set by Arrange.
    private void BuildEvent(RectTransform root, Entry entry, Action<TimelineEvent>? select)
    {
        if (_month.ColumnOf(entry.Event.Date) is not { } column)
            return;
        var name = column == MonthTrack.Days ? $"{MercText.Day(entry.Event.Date)}: {entry.Name}" : entry.Name;
        var (widget, text) = select != null && !entry.Passed ? Pressable(root, name, entry, select) : Still(root, name);
        var namedRight = column <= LastNamedRight;
        text.fontSize = NameSize;
        text.color = Color.white;
        text.alignment = namedRight ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;
        text.textWrappingMode = TextWrappingModes.NoWrap;

        const float squareEnd = NameGap + SquareSize;
        var width = squareEnd + NameGap + Mathf.Ceil(text.GetPreferredValues(name).x) + NameGap;
        var centre = (column + 0.5f) * _columnWidth;
        var from = namedRight ? centre - SquareSize / 2f - NameGap : centre + SquareSize / 2f + NameGap - width;
        Stretch(text.rectTransform, namedRight ? squareEnd + NameGap : NameGap, namedRight ? NameGap : squareEnd + NameGap);
        var square = NativeWidgets.Fill(widget, "MercHavoc.Kind", entry.Color);
        square.anchorMin = square.anchorMax = square.pivot = new Vector2(namedRight ? 0f : 1f, 0.5f);
        square.sizeDelta = new Vector2(SquareSize, SquareSize);
        square.anchoredPosition = new Vector2(namedRight ? NameGap : -NameGap, 0f);
        if (entry.Passed)
            _passing.Add((widget.gameObject.AddComponent<CanvasGroup>(), entry.Event.Date));
        _events.Add((widget, from, from + width));
    }

    private (RectTransform Widget, TMP_Text Text) Pressable(Transform root, string name, Entry entry, Action<TimelineEvent> select)
    {
        TMP_Text label = null!;
        var button = NativeWidgets.BareButton(root, name, () => select(entry.Event), (b, text) =>
        {
            label = text;
            ButtonStyle.Entry.Apply(b);
        });
        Underline(button.transform);
        _pressable.Add((button, entry.Event));
        return ((RectTransform)button.transform, label);
    }

    private static (RectTransform Widget, TMP_Text Text) Still(Transform root, string name)
    {
        var widget = NativeWidgets.Fill(root, $"MercHavoc.Event {name}", Color.clear);
        return (widget, NativeWidgets.Label(widget, name));
    }

    private static void Underline(Transform widget)
    {
        var line = NativeWidgets.Fill(widget, UnderlineName, NativeWidgets.SelectedColor);
        line.anchorMax = new Vector2(1f, 0f);
        line.pivot = new Vector2(0.5f, 0f);
        line.sizeDelta = new Vector2(0f, UnderlineHeight);
        line.gameObject.SetActive(false);
    }

    // From the left and bottom edges of its parent.
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    // From the left edge of its parent, and from bottom up to its top.
    private static void Upright(RectTransform rect, float x, float width, float bottom = 0f)
    {
        rect.anchorMin = rect.pivot = Vector2.zero;
        rect.anchorMax = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(x, bottom);
        rect.offsetMax = new Vector2(x + width, 0f);
    }

    private static void Stretch(RectTransform rect, float left, float right)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, 0f);
        rect.offsetMax = new Vector2(-right, 0f);
    }

    /// <summary>An event on the track: its name and its kind's colour, and whether it has passed.</summary>
    internal sealed class Entry
    {
        public Entry(TimelineEvent timelineEvent, string name, Color color, bool passed = false)
        {
            Event = timelineEvent;
            Name = name;
            Color = color;
            Passed = passed;
        }

        public TimelineEvent Event { get; }
        public string Name { get; }
        public Color Color { get; }
        public bool Passed { get; }
    }
}
