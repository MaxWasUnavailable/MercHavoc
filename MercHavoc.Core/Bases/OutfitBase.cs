using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Bases;

/// <summary>
///     An outfit's base: the entry fitted in each section, by id, and what the fitted entries' effects add up to. A section
///     without a fitted entry, or with one the content doesn't know, counts as at its start. Ids the content doesn't know
///     are kept and do nothing.
/// </summary>
public sealed class OutfitBase
{
    private readonly BaseCatalog _catalog;
    private readonly Dictionary<string, string> _fitted;

    /// <summary>
    ///     A base of the sections in <paramref name="catalog" /> with the entry ids <paramref name="fitted" /> by section id;
    ///     a section left out has its start.
    /// </summary>
    public OutfitBase(BaseCatalog catalog, IEnumerable<KeyValuePair<string, string>>? fitted = null)
    {
        _catalog = catalog;
        _fitted = catalog.Sections.Where(section => section.Start != null).ToDictionary(section => section.Id, section => section.Start!.Id);
        foreach (var entry in fitted ?? [])
            _fitted[entry.Key] = entry.Value;
    }

    /// <summary>The fitted entry ids by section id, ordered by section id.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Fitted => _fitted.OrderBy(entry => entry.Key, StringComparer.Ordinal).ToList();

    /// <summary>The most units the outfit fields in one squad, the main unit included; at least 1.</summary>
    public int SquadLimit => Highest<SquadEffect>(effect => effect.Units);

    /// <summary>The most units in work at once; at least 1.</summary>
    public int Berths => Highest<BerthsEffect>(effect => effect.Units);

    /// <summary>The entry in effect in the section <paramref name="sectionId" />, or null if it is empty or there is no such section.</summary>
    public BaseEntry? EntryIn(string sectionId) => _catalog.Section(sectionId) is { } section ? EntryIn(section) : null;

    /// <summary>The effects of kind <typeparamref name="T" /> of the entries in effect, in the sections' order.</summary>
    public IEnumerable<T> Effects<T>() where T : BaseEffect => _catalog.Sections.SelectMany(section => EntryIn(section)?.Effects ?? []).OfType<T>();

    private BaseEntry? EntryIn(BaseSection section) => (_fitted.TryGetValue(section.Id, out var id) ? section.Entry(id) : null) ?? section.Start;

    private int Highest<T>(Func<T, int> value) where T : BaseEffect => Effects<T>().Select(value).DefaultIfEmpty(1).Max();
}
