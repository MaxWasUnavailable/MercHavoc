using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Economy;

/// <summary>A listing's value for one of a filter's facets: its label and its place among the facet's values.</summary>
/// <param name="Label">The value as the filter shows it.</param>
/// <param name="Order">Where the value comes among the facet's values; values of one order come by label.</param>
public sealed record FacetValue(string Label, int Order);

/// <summary>What a <see cref="MarketFilter" /> tests of a listing.</summary>
/// <param name="Name">The listing's name, which the search text is matched with.</param>
/// <param name="Values">The listing's value for each of the filter's facets, by facet, its type first; null for a facet it has no value for.</param>
/// <param name="Price">Scrip the listing sells for.</param>
public sealed record FilterListing(string Name, IReadOnlyList<FacetValue?> Values, int Price);

/// <summary>
///     Narrows a market list by a search text, by facets, such as a weapon's type and size, and by affordability. Each
///     facet has one value selected or none; a listing passes when its name or type has every word of the search text, it
///     has every selected value and, while only affordable listings are shown, the funds cover its price. A facet can be
///     filtered by when the listings have at least two of its values; a selection no listing has is kept but ignored until
///     one has it.
/// </summary>
public sealed class MarketFilter
{
    private readonly string?[] _selected;

    /// <summary>Creates a filter of <paramref name="facets" /> facets with nothing selected.</summary>
    public MarketFilter(int facets) => _selected = new string?[facets];

    /// <summary>The number of facets.</summary>
    public int Facets => _selected.Length;

    /// <summary>The search text; blank searches for nothing.</summary>
    public string Search { get; set; } = "";

    /// <summary>Whether the search text has a word to search for.</summary>
    public bool IsSearching => Words().Length > 0;

    /// <summary>Whether only listings the funds cover are shown.</summary>
    public bool AffordableOnly { get; private set; }

    /// <summary>
    ///     The values of <paramref name="facet" /> among <paramref name="listings" />, each once, by order and label; empty
    ///     when they have fewer than two, which leaves nothing to choose.
    /// </summary>
    public IReadOnlyList<string> Options(IEnumerable<FilterListing> listings, int facet)
    {
        var options = listings
            .Select(listing => facet < listing.Values.Count ? listing.Values[facet] : null)
            .OfType<FacetValue>()
            .GroupBy(value => value.Label, StringComparer.OrdinalIgnoreCase)
            .Select(values => values.First())
            .OrderBy(value => value.Order)
            .ThenBy(value => value.Label, StringComparer.OrdinalIgnoreCase)
            .Select(value => value.Label)
            .ToList();
        return options.Count < 2 ? [] : options;
    }

    /// <summary>The value of <paramref name="facet" /> that narrows <paramref name="listings" />, or null when none does.</summary>
    public string? Selected(IEnumerable<FilterListing> listings, int facet) =>
        _selected[facet] is { } label && Options(listings, facet).Contains(label, StringComparer.OrdinalIgnoreCase) ? label : null;

    /// <summary>Whether anything narrows <paramref name="listings" />: a search text, a selected value or affordability.</summary>
    public bool IsActive(IReadOnlyCollection<FilterListing> listings) =>
        AffordableOnly || IsSearching || Enumerable.Range(0, Facets).Any(facet => Selected(listings, facet) != null);

    /// <summary>Selects <paramref name="label" /> for <paramref name="facet" />; null clears it.</summary>
    public void Select(int facet, string? label) => _selected[facet] = label;

    /// <summary>Switches between showing every listing and only those the funds cover.</summary>
    public void ToggleAffordable() => AffordableOnly = !AffordableOnly;

    /// <summary>The <paramref name="items" /> whose listing passes the filter at <paramref name="funds" />, in their order.</summary>
    public IReadOnlyList<T> Apply<T>(IReadOnlyList<T> items, Func<T, FilterListing> listing, int funds)
    {
        var listings = items.Select(listing).ToList();
        var selected = Enumerable.Range(0, Facets).Select(facet => Selected(listings, facet)).ToList();
        var words = Words();
        return items.Where((_, index) => Passes(listings[index], words, selected, funds)).ToList();
    }

    private string[] Words() => Search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private bool Passes(FilterListing listing, IReadOnlyList<string> words, IReadOnlyList<string?> selected, int funds)
    {
        if (AffordableOnly && listing.Price > funds)
            return false;
        if (!words.All(word => Has(listing.Name, word) || Has(listing.Values.FirstOrDefault()?.Label ?? "", word)))
            return false;
        for (var facet = 0; facet < selected.Count; facet++)
        {
            var value = facet < listing.Values.Count ? listing.Values[facet] : null;
            if (selected[facet] is { } label && !string.Equals(value?.Label, label, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }

    private static bool Has(string text, string word) => text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
}
