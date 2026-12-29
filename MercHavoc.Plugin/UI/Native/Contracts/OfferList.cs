using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Text;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Worlds;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The right part of the strategic map: the board's offers, sorted by the order picked over them, a notice under them,
///     and the news, which is hidden while there is none. The keys and the gamepad move along the sorting, the rows and the
///     Details of the open one.
/// </summary>
internal sealed class OfferList
{
    /// <summary>Where the list's part of the map begins, in map units.</summary>
    public const float Left = 1317f;

    // Where it ends, past the crosshair's rect, and what it leaves of the map's frame.
    private const float Right = 1888f;
    private const float FrameMargin = 3f;

    private const float Margin = 14f;
    private const float RowSpacing = 5.25f;
    private const int Padding = 10;
    private const float SortWidth = 88f;
    private const float SortHeight = 30f;
    private const float NewsDayWidth = 74f;
    private const float TextSize = 16.5f;

    private static readonly Color Ground = new(0.059f, 0.059f, 0.063f);
    private static OfferOrder _order = OfferOrder.Pay;

    private readonly List<OfferRow> _rows = [];
    private readonly RectTransform _list;
    private readonly RectTransform _news;
    private readonly TMP_Text _count;
    private readonly TMP_Text _notice;
    private readonly List<Button> _sorting;
    private readonly SelectionMarks<OfferOrder> _marks;
    private IReadOnlyList<NewsLine> _newsShown = [];
    private GameObject? _focus;

    /// <summary>Adds the list at the right of <paramref name="map" />.</summary>
    public OfferList(RectTransform map)
    {
        Root = NativeWidgets.Fill(map, "MercHavoc.OfferList", Ground);
        Root.anchorMin = Vector2.zero;
        Root.anchorMax = Vector2.up;
        Root.offsetMin = new Vector2(Left, FrameMargin);
        Root.offsetMax = new Vector2(Right, -FrameMargin);
        // The map's own controls lie under it.
        Root.GetComponent<Image>().raycastTarget = true;

        var column = NativeWidgets.Column(Root, Margin);
        column.offsetMin = new Vector2(Margin, Margin);
        column.offsetMax = new Vector2(-Margin, -Margin);

        var offers = Section(column, "Contracts");
        NativeWidgets.Layout(offers.parent).flexibleHeight = 1f;
        _count = Count(offers.parent);
        var sorting = NativeWidgets.Row(offers, expandWidth: false);
        sorting.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
        var caption = NativeWidgets.Label(sorting, "Sort by", NativeWidgets.MutedColor);
        caption.fontSize = TextSize;
        caption.textWrappingMode = TextWrappingModes.NoWrap;
        var captionLayout = NativeWidgets.Layout(caption);
        captionLayout.minWidth = captionLayout.preferredWidth = SortWidth;
        captionLayout.flexibleWidth = 0f;
        _marks = NativeWidgets.FilterButtons(sorting, _order, Sort);
        _sorting = sorting.GetComponentsInChildren<Button>(true).ToList();
        foreach (var layout in _sorting.Select(NativeWidgets.Layout))
        {
            layout.minHeight = layout.preferredHeight = SortHeight;
            layout.preferredWidth = 0f;
            layout.flexibleWidth = 1f;
        }

        _list = NativeWidgets.ScrollList(offers, RowSpacing);
        _notice = NativeWidgets.Label(offers, "", NativeWidgets.RefusalColor);
        _notice.gameObject.SetActive(false);

        _news = Section(column, "News");
        _news.GetComponent<VerticalLayoutGroup>().spacing = 0f;
        NativeWidgets.Layout(_news.parent).flexibleHeight = 0f;
        _news.parent.gameObject.SetActive(false);
    }

    /// <summary>The list's part of the map.</summary>
    public RectTransform Root { get; }

    /// <summary>The rows, as sorted.</summary>
    public IReadOnlyList<OfferRow> Rows => _rows;

    /// <summary>The notice under the rows, or empty.</summary>
    public string Notice
    {
        set
        {
            _notice.text = value;
            _notice.color = NativeWidgets.RefusalColor;
            _notice.gameObject.SetActive(value.Length > 0);
        }
    }

    /// <summary>Shows <paramref name="message" /> as the notice, which refuses nothing.</summary>
    public void Tell(string message)
    {
        Notice = message;
        _notice.color = NativeWidgets.SelectedColor;
    }

    /// <summary>
    ///     Lists <paramref name="offers" /> anew, none of them open, and the news; a click on a row runs
    ///     <paramref name="onClick" /> with its contract's id. The accepted contract, for which <paramref name="statusOf" /> has a
    ///     status, comes first in any order.
    /// </summary>
    public void Fill(IReadOnlyList<BoardOffer> offers, Func<Contract, string?> statusOf, Action<string> onClick)
    {
        _rows.Clear();
        NativeWidgets.Discard(_list);
        _rows.AddRange(offers.Select(offer => new OfferRow(_list, offer, statusOf(offer.Contract), () => onClick(offer.Contract.Id))));
        _count.text = offers.Count.ToString();
        Notice = "";
        Arrange();
        ShowNews();
        // Gives the rows their width; the list's root controls no layout, so rebuilding it would reach none of them.
        Canvas.ForceUpdateCanvases();
        foreach (var row in _rows)
            row.Fit();
    }

    /// <summary>Links the controls for navigation; to be called when a row was opened or closed.</summary>
    public void Link()
    {
        var first = _rows.Count > 0 ? _rows[0].Button : null;
        for (var i = 0; i < _sorting.Count; i++)
            NavigationKeys.Link(_sorting[i], down: first, left: i > 0 ? _sorting[i - 1] : null, right: i < _sorting.Count - 1 ? _sorting[i + 1] : null);

        Selectable above = _sorting[(int)_order];
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var next = i < _rows.Count - 1 ? _rows[i + 1].Button : null;
            NavigationKeys.Link(row.Button, above, row.Details != null ? row.Details : next, right: row.Details);
            above = row.Button;
            if (row.Details == null)
                continue;
            NavigationKeys.Link(row.Details, row.Button, row.Action != null ? row.Action : next, row.Button);
            above = row.Details;
            if (row.Action == null)
                continue;
            NavigationKeys.Link(row.Action, row.Details, next);
            above = row.Action;
        }
    }

    /// <summary>Gives the focus to the open row's action or its Details, or without one to the first row.</summary>
    public void Focus()
    {
        var open = _rows.FirstOrDefault(r => r.Details != null);
        var control = open?.Action ?? open?.Details ?? _rows.FirstOrDefault()?.Button ?? _sorting[0];
        EventSystem.current.SetSelectedGameObject(control.gameObject);
    }

    /// <summary>
    ///     Scrolls to the row that the keys or the stick moved the focus to; to be called each frame. A pointer pressed on a
    ///     row leaves the list where it is, so its click lands.
    /// </summary>
    public void Follow()
    {
        var focus = EventSystem.current == null ? null : EventSystem.current.currentSelectedGameObject;
        if (focus == _focus)
            return;

        _focus = focus;
        if (focus == null || (Mouse.current != null && Mouse.current.leftButton.isPressed))
            return;
        if (_rows.FirstOrDefault(r => focus.transform.IsChildOf(r.Rect)) is { } row)
            Reveal(row);
    }

    /// <summary>Scrolls as little as it takes to show <paramref name="row" /> with what is open under it.</summary>
    public void Reveal(OfferRow row)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(_list);
        var scroll = _list.GetComponentInParent<ScrollRect>(true);
        var top = -(row.Rect.anchoredPosition.y + row.Rect.rect.yMax);
        var bottom = -(row.Rect.anchoredPosition.y + row.Rect.rect.yMin);
        var height = scroll.viewport.rect.height;
        var shown = Mathf.Min(Mathf.Max(_list.anchoredPosition.y, bottom - height), top);
        _list.anchoredPosition = new Vector2(_list.anchoredPosition.x, Mathf.Max(0f, shown));
    }

    private void Sort(OfferOrder order)
    {
        if (!_marks.Select(order))
            return;
        _order = order;
        Arrange();
        if (_rows.FirstOrDefault(r => r.Details != null) is { } open)
            Reveal(open);
    }

    private void Arrange()
    {
        var sorted = BoardOffer.Sorted(_rows.Select(r => r.Offer), _order).Select(offer => _rows.First(r => r.Offer == offer))
            .OrderBy(r => r.Status == null).ToList();
        _rows.Clear();
        _rows.AddRange(sorted);
        foreach (var row in _rows)
            row.MoveToEnd();
        Link();
    }

    /// <summary>Shows the news of the day, where it isn't what shows already.</summary>
    public void ShowNews()
    {
        var lines = OutfitWar.NewsLines.Take(News.Shown).ToList();
        if (lines.SequenceEqual(_newsShown))
            return;
        _newsShown = lines;
        _news.parent.gameObject.SetActive(lines.Count > 0);
        NativeWidgets.Refill(_news, body =>
        {
            foreach (var line in lines)
            {
                var row = NativeWidgets.Row(body, 6f, false);
                var day = NewsText(row, Formats.Day(line.Day), NativeWidgets.MutedColor);
                day.minWidth = day.preferredWidth = NewsDayWidth;
                var text = NewsText(row, line.Text, Color.white);
                text.preferredWidth = 0f;
                text.flexibleWidth = 1f;
            }
        });
    }

    private static LayoutElement NewsText(Transform row, string value, Color colour)
    {
        var text = NativeWidgets.Label(row, value, colour);
        text.fontSize = TextSize;
        // A line can hold an outfit's name as typed.
        text.richText = false;
        return NativeWidgets.Layout(text);
    }

    private static RectTransform Section(Transform parent, string title)
    {
        var body = ContractDetails.Section(parent, title);
        var group = body.GetComponent<VerticalLayoutGroup>();
        group.padding = new RectOffset(Padding, Padding, Padding, Padding);
        group.spacing = RowSpacing;
        return body;
    }

    // At the right of the section's title.
    private static TMP_Text Count(Transform section)
    {
        var title = section.GetComponentInChildren<TMP_Text>(true);
        var count = NativeWidgets.Label(title.transform.parent, "", title.color);
        count.fontSize = title.fontSize;
        count.alignment = TextAlignmentOptions.Right;
        NativeWidgets.Layout(count).ignoreLayout = true;
        count.rectTransform.anchorMin = Vector2.zero;
        count.rectTransform.anchorMax = Vector2.one;
        count.rectTransform.offsetMin = Vector2.zero;
        count.rectTransform.offsetMax = new Vector2(-Padding, 0f);
        return count;
    }
}
