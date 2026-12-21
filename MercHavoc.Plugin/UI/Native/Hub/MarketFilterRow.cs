using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The market's filter row: a search field; for a filter with facets, a dropdown of the kinds of the listings (the
///     filter's last facet) and, for the kind chosen or the only kind there is, a dropdown per facet of that kind its
///     listings have values to choose from; "Affordable" for listings for sale; a note, such as the next restock; and the
///     number of listings shown. The controls change the <see cref="MarketFilter" /> in place, so they keep their focus;
///     one that narrows the list is marked as a selected filter button is. Choosing another kind clears the other facets.
///     The row is as wide as <see cref="Columns" /> of <see cref="SubTabBar.ButtonWidth" />, under the tabs above it; the
///     search field and the dropdowns narrow to fit it.
/// </summary>
internal sealed class MarketFilterRow
{
    private const int Columns = 5;
    private const float Spacing = 6f;
    private const float AffordableWidth = 140f;
    private const float DropdownWidth = 200f;
    private const float MinFieldWidth = 150f;
    private const string WidestCount = "000 of 000";

    private readonly TMP_Text _count;
    private readonly MarketFilter _filter;
    private readonly Dictionary<string, List<(int Facet, TMP_Dropdown Dropdown)>> _kindDropdowns = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     Adds the row of <paramref name="filter" /> over <paramref name="listings" /> to <paramref name="parent" />;
    ///     <paramref name="facetNames" /> names the facets of a kind, by its label, as their "All" entries show them.
    /// </summary>
    public MarketFilterRow(Transform parent, MarketFilter filter, IReadOnlyList<FilterListing> listings, Func<string, IReadOnlyList<string>> facetNames,
        bool forSale, string? note)
    {
        _filter = filter;
        var outer = NativeWidgets.Row(parent, expandWidth: false);
        Root = outer.gameObject;
        var row = NativeWidgets.Row(outer, Spacing, false);
        Width(row, Columns * SubTabBar.ButtonWidth + (Columns - 1) * Spacing);

        TMP_InputField search = null!;
        search = NativeFields.SearchField(row, "Search", filter.Search, text =>
        {
            filter.Search = text;
            NativeWidgets.Mark(search, filter.IsSearching);
            Changed?.Invoke();
        });
        if (filter.IsSearching)
            NativeWidgets.Mark(search, true);
        var searchLayout = NativeWidgets.Layout(search);
        searchLayout.flexibleWidth = 1f;
        searchLayout.minWidth = MinFieldWidth;

        if (filter.Facets > 0)
            FacetDropdowns(row, listings, facetNames);

        if (forSale)
            Affordable(row, filter);
        if (note != null)
        {
            var label = NativeWidgets.Label(row, note, NativeWidgets.SelectedColor);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Left;
            var noteLayout = NativeWidgets.Layout(label);
            noteLayout.minHeight = searchLayout.minHeight;
            noteLayout.minWidth = label.GetPreferredValues(note).x;
        }

        _count = NativeWidgets.Label(row, "", NativeWidgets.MutedColor);
        _count.alignment = TextAlignmentOptions.Right;
        _count.textWrappingMode = TextWrappingModes.NoWrap;
        var countLayout = NativeWidgets.Layout(_count);
        countLayout.minWidth = _count.GetPreferredValues(WidestCount).x;
        countLayout.minHeight = searchLayout.minHeight;
    }

    /// <summary>The row's root object.</summary>
    public GameObject Root { get; }

    /// <summary>Raised after each change of the filter.</summary>
    public event Action? Changed;

    private int KindFacet => _filter.Facets - 1;

    /// <summary>Shows how many of the listings the filter leaves; only their number when it leaves them all unfiltered.</summary>
    public void Count(int shown, int all, bool narrowed) => _count.text = narrowed ? $"{shown} of {all}" : all.ToString();

    // The kinds' dropdown and each kind's facet dropdowns, of which only the chosen kind's show.
    private void FacetDropdowns(Transform row, IReadOnlyList<FilterListing> listings, Func<string, IReadOnlyList<string>> facetNames)
    {
        var kinds = listings.Select(listing => listing.Values[KindFacet]?.Label).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (_filter.Options(listings, KindFacet) is { Count: > 0 } kindOptions)
            Dropdown(row, KindFacet, ["All Kinds", .. kindOptions], _filter.Selected(listings, KindFacet), ShowKind);

        foreach (var kind in kinds)
        {
            var ofKind = listings.Where(listing => string.Equals(listing.Values[KindFacet]?.Label, kind, StringComparison.OrdinalIgnoreCase)).ToList();
            var names = facetNames(kind);
            var dropdowns = _kindDropdowns[kind] = [];
            for (var facet = 0; facet < KindFacet; facet++)
                if (_filter.Options(ofKind, facet) is { Count: > 0 } options)
                    dropdowns.Add((facet, Dropdown(row, facet, [$"All {names[facet]}", .. options], _filter.Selected(ofKind, facet), null)));
        }

        ShowKind(_filter.Selected(listings, KindFacet) ?? (kinds.Count == 1 ? kinds[0] : null), false);
    }

    // Shows the facet dropdowns of kind; a change of the kind clears the other facets.
    private void ShowKind(string? kind, bool changed)
    {
        foreach (var (shownKind, dropdowns) in _kindDropdowns)
        foreach (var (facet, dropdown) in dropdowns)
        {
            var shown = string.Equals(shownKind, kind, StringComparison.OrdinalIgnoreCase);
            if (changed)
            {
                _filter.Select(facet, null);
                dropdown.SetValueWithoutNotify(0);
                NativeWidgets.Mark(dropdown, false);
            }

            dropdown.gameObject.SetActive(shown);
        }
    }

    private TMP_Dropdown Dropdown(Transform row, int facet, List<string> options, string? selected, Action<string?, bool>? picked)
    {
        var index = selected == null ? 0 : options.FindIndex(option => string.Equals(option, selected, StringComparison.OrdinalIgnoreCase));
        TMP_Dropdown dropdown = null!;
        dropdown = NativeFields.Dropdown(row, options, index, pick =>
        {
            var label = pick == 0 ? null : options[pick];
            _filter.Select(facet, label);
            NativeWidgets.Mark(dropdown, pick != 0);
            picked?.Invoke(label, true);
            Changed?.Invoke();
        });
        if (index != 0)
            NativeWidgets.Mark(dropdown, true);
        Width(dropdown, DropdownWidth);
        NativeWidgets.Layout(dropdown).minWidth = MinFieldWidth;
        return dropdown;
    }

    private void Affordable(Transform row, MarketFilter filter)
    {
        Button button = null!;
        button = NativeWidgets.FilterButton(row, "Affordable", () =>
        {
            filter.ToggleAffordable();
            NativeWidgets.Mark(button, filter.AffordableOnly);
            Changed?.Invoke();
        }, filter.AffordableOnly);
        Width(button, AffordableWidth);
    }

    private static void Width(Component widget, float width)
    {
        var layout = NativeWidgets.Layout(widget);
        layout.preferredWidth = width;
        layout.flexibleWidth = 0f;
    }
}
