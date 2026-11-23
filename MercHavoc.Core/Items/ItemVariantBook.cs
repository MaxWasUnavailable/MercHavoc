using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Items;

/// <summary>
///     The item variants of every item variant file, by key. An id and a name are used once across the files: a later item
///     variant with one already taken is an error and left out.
/// </summary>
public sealed class ItemVariantBook
{
    private readonly Dictionary<string, ItemVariant> _itemVariants;

    private ItemVariantBook(IReadOnlyList<ItemVariant> itemVariants, IReadOnlyList<string> errors)
    {
        All = itemVariants;
        Errors = errors;
        _itemVariants = itemVariants.ToDictionary(itemVariant => itemVariant.Key, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>A book without item variants.</summary>
    public static ItemVariantBook Empty { get; } = new([], []);

    /// <summary>The item variants, in load order.</summary>
    public IReadOnlyList<ItemVariant> All { get; }

    /// <summary>Problems found loading or checking the item variants; one with problems is left out.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     The book of the item variant files <paramref name="files" />, as (name, JSON) pairs read in the order given.
    ///     Problems are reported in <see cref="Errors" />, never thrown.
    /// </summary>
    public static ItemVariantBook Parse(IEnumerable<(string Source, string Json)> files)
    {
        var errors = new List<string>();
        var kept = new List<ItemVariant>();
        var sourcesById = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var byName = new Dictionary<string, ItemVariant>(StringComparer.OrdinalIgnoreCase);
        foreach (var (source, json) in files)
        {
            var file = ItemVariantFile.Parse(json, source);
            errors.AddRange(file.Errors);
            foreach (var itemVariant in file.ItemVariants)
                if (sourcesById.TryGetValue(itemVariant.Id, out var taken))
                    errors.Add($"{ItemVariantFile.Where(source, itemVariant.Id)}: the id is used by another item variant in {taken}");
                else if (byName.TryGetValue(itemVariant.Name, out var other))
                    errors.Add($"{ItemVariantFile.Where(source, itemVariant.Id)}: the name '{itemVariant.Name}' is used by item variant '{other.Id}' in {sourcesById[other.Id]}");
                else
                {
                    sourcesById.Add(itemVariant.Id, source);
                    byName.Add(itemVariant.Name, itemVariant);
                    kept.Add(itemVariant);
                }
        }

        return new ItemVariantBook(kept, errors);
    }

    /// <summary>The item variant with the key <paramref name="key" /> (<see cref="ItemKey" />), or null if there is none.</summary>
    public ItemVariant? Find(string key) => _itemVariants.TryGetValue(key, out var itemVariant) ? itemVariant : null;

    /// <summary>
    ///     This book with only the item variants that check out (<see cref="ItemVariant.Checked" />), each with its traits;
    ///     its <see cref="Errors" /> are the problems found.
    /// </summary>
    public ItemVariantBook Checked(ContentCatalog content, TraitBook traits, Func<string, bool> isSupport)
    {
        var errors = new List<string>();
        var kept = new List<ItemVariant>();
        foreach (var itemVariant in All)
        {
            if (itemVariant.Checked(content, traits, isSupport, out var problems) is { } passed)
                kept.Add(passed);
            errors.AddRange(problems);
        }

        return new ItemVariantBook(kept, errors);
    }
}
