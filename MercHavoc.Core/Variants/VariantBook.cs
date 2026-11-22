using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Variants;

/// <summary>
///     The variants of every variant file, by id. Several files may hold variants of one chassis, but a variant id is
///     used once across all of them: a later variant with an id already taken is an error and left out.
/// </summary>
public sealed class VariantBook
{
    private readonly Dictionary<string, Variant> _variants = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates a book of <paramref name="variants" />; a variant whose id is taken is reported in <see cref="Errors" />.</summary>
    public VariantBook(IEnumerable<Variant> variants, IEnumerable<string>? errors = null, IEnumerable<string>? skipped = null,
        IEnumerable<string>? notes = null)
    {
        Skipped = (skipped ?? []).ToList();
        Notes = (notes ?? []).ToList();
        var problems = (errors ?? []).ToList();
        var all = new List<Variant>();
        foreach (var variant in variants)
            if (_variants.ContainsKey(variant.Id))
                problems.Add($"Variant '{variant.Id}': the id is used by another variant");
            else
            {
                _variants.Add(variant.Id, variant);
                all.Add(variant);
            }

        All = all;
        Errors = problems;
    }

    /// <summary>A book without variants.</summary>
    public static VariantBook Empty { get; } = new([]);

    /// <summary>The variants, in load order.</summary>
    public IReadOnlyList<Variant> All { get; }

    /// <summary>Problems found loading or checking the variants; a variant with problems is left out.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>The ids of the variants left out because a mod they require isn't installed.</summary>
    public IReadOnlyList<string> Skipped { get; }

    /// <summary>One info line per skipped variant; skipping is no error.</summary>
    public IReadOnlyList<string> Notes { get; }

    /// <summary>True if the variant <paramref name="id" /> was skipped for a missing mod.</summary>
    public bool IsSkipped(string id) => Skipped.Contains(id, StringComparer.OrdinalIgnoreCase);

    /// <summary>The modded items the variants that appear in <paramref name="place" /> require: content has opted them in there.</summary>
    public IReadOnlyCollection<string> OptedIn(VariantAvailability place) =>
        In(place).SelectMany(variant => variant.Requires).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>
    ///     The book of the variant files <paramref name="files" />, as (name, JSON) pairs read in the order given. A
    ///     variant with problems is left out and its problems reported in <see cref="Errors" />.
    /// </summary>
    public static VariantBook Parse(IEnumerable<(string Source, string Json)> files)
    {
        var parsed = files.Select(file => VariantFile.Parse(file.Json, file.Source)).ToList();
        return new VariantBook(parsed.SelectMany(file => file.Variants), parsed.SelectMany(file => file.Errors));
    }

    /// <summary>The variant with id <paramref name="id" />, or null if there is none.</summary>
    public Variant? Find(string id) => _variants.TryGetValue(id, out var variant) ? variant : null;

    /// <summary>The chassis among <paramref name="chassis" /> that no variant in this book is built on, in the order given.</summary>
    public IReadOnlyList<string> WithoutVariants(IEnumerable<string> chassis)
    {
        var covered = new HashSet<string>(All.Select(variant => variant.Chassis), StringComparer.OrdinalIgnoreCase);
        return chassis.Where(guid => !covered.Contains(guid)).ToList();
    }

    /// <summary>
    ///     The stock variant of the chassis <paramref name="chassis" />: its first variant in load order that is a plain build
    ///     (<see cref="Variant.IsPlain" />), or null if it has none.
    /// </summary>
    public Variant? Stock(string chassis) =>
        All.FirstOrDefault(variant => variant.IsPlain && string.Equals(variant.Chassis, chassis, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     The variants, stock variants aside, that don't differ from their chassis's stock variant
    ///     (<see cref="Variant.DiffersFrom" />), in load order.
    /// </summary>
    public IReadOnlyList<Variant> SameAsStock() =>
        All.Where(variant => Stock(variant.Chassis) is { } stock && !ReferenceEquals(stock, variant) && !variant.DiffersFrom(stock)).ToList();

    /// <summary>The variants that appear in <paramref name="place" />.</summary>
    public IEnumerable<Variant> In(VariantAvailability place) => All.Where(variant => variant.AppearsIn(place));

    /// <summary>
    ///     This book with only the variants that check out against <paramref name="content" /> and
    ///     <paramref name="traits" /> (none without it), each with its chassis changes worked out
    ///     (<see cref="Variant.Checked" />); its <see cref="Errors" /> are the problems found. A variant that requires an
    ///     item <paramref name="content" /> lacks is skipped (<see cref="Skipped" />), not checked; one that names a modded
    ///     item without requiring it is an error.
    /// </summary>
    public VariantBook Checked(ContentCatalog content, TraitBook? traits = null)
    {
        var skipped = new List<Variant>();
        var checkedVariants = new List<(Variant? variant, IReadOnlyList<string> problems)>();
        foreach (var variant in All)
            if (content.Missing(variant.Requires) is { Count: > 0 } missing)
                skipped.Add(variant);
            else
                checkedVariants.Add((variant.Checked(content.Allowing(variant.Requires), traits ?? TraitBook.Empty, out var problems), problems));

        return new VariantBook(checkedVariants.Where(c => c.variant != null).Select(c => c.variant!), checkedVariants.SelectMany(c => c.problems),
            skipped.Select(v => v.Id),
            skipped.Select(v => $"Variant '{v.Id}' is skipped: it requires {string.Join(", ", content.Missing(v.Requires))}, which isn't installed"));
    }
}
