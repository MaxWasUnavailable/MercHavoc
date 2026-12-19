using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>
///     The market's filter row: a search field, a dropdown per facet the listings have values to choose from, "Affordable"
///     for listings for sale, and the number of listings shown. The controls change the <see cref="MarketFilter" /> in
///     place, so they keep their focus; one that narrows the list is marked as a selected filter button is. They sit in
///     columns of <see cref="SubTabBar.ButtonWidth" />, under the tabs above them.
/// </summary>
internal sealed class MarketFilterRow
{
    private const int Columns = 5;
    private const float Spacing = 6f;
    private const float AffordableWidth = 140f;

    private readonly TMP_Text _count;

    /// <summary>
    ///     Adds the row of <paramref name="filter" /> over <paramref name="listings" /> to <paramref name="parent" />;
    ///     <paramref name="facets" /> names the facets as their "All" entries show them.
    /// </summary>
    public MarketFilterRow(Transform parent, MarketFilter filter, IReadOnlyList<FilterListing> listings, IReadOnlyList<string> facets, bool forSale)
    {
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
        NativeWidgets.Layout(search).flexibleWidth = 1f;

        for (var facet = 0; facet < filter.Facets; facet++)
            if (filter.Options(listings, facet) is { Count: > 0 } options)
                FacetDropdown(row, filter, facet, [$"All {facets[facet]}", .. options], filter.Selected(listings, facet));

        var end = NativeWidgets.Row(row, Spacing, false);
        Width(end, SubTabBar.ButtonWidth);
        if (forSale)
            Affordable(end, filter);
        _count = NativeWidgets.Label(end, "", NativeWidgets.MutedColor);
        _count.alignment = TextAlignmentOptions.Right;
        _count.textWrappingMode = TextWrappingModes.NoWrap;
        var countLayout = NativeWidgets.Layout(_count);
        countLayout.flexibleWidth = 1f;
        countLayout.minHeight = NativeWidgets.Layout(search).minHeight;
    }

    /// <summary>The row's root object.</summary>
    public GameObject Root { get; }

    /// <summary>Raised after each change of the filter.</summary>
    public event Action? Changed;

    /// <summary>Shows how many of the listings the filter leaves; only their number when it leaves them all unfiltered.</summary>
    public void Count(int shown, int all, bool narrowed) => _count.text = narrowed ? $"{shown} of {all}" : all.ToString();

    private void FacetDropdown(Transform row, MarketFilter filter, int facet, List<string> options, string? selected)
    {
        var index = selected == null ? 0 : options.FindIndex(option => string.Equals(option, selected, StringComparison.OrdinalIgnoreCase));
        TMP_Dropdown dropdown = null!;
        dropdown = NativeFields.Dropdown(row, options, index, picked =>
        {
            filter.Select(facet, picked == 0 ? null : options[picked]);
            NativeWidgets.Mark(dropdown, picked != 0);
            Changed?.Invoke();
        });
        if (index != 0)
            NativeWidgets.Mark(dropdown, true);
        Width(dropdown, SubTabBar.ButtonWidth);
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
