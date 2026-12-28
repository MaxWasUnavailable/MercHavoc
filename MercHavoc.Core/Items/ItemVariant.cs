using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;

namespace MercHavoc.Core.Items;

/// <summary>Where an item variant appears.</summary>
public enum ItemVariantAvailability
{
    /// <summary>The market sells it.</summary>
    Market
}

/// <summary>A named build of a stock weapon or module: its base item with effects, traits and a weapon's faults, as an item of its own.</summary>
/// <param name="Id">Stable identifier; its <see cref="Key" /> is what stock and loadouts hold.</param>
/// <param name="Item">Identifier of the base item.</param>
/// <param name="Name">The display name.</param>
/// <param name="TraitIds">The ids of its traits, defined in the trait files; at least one for an item variant without <see cref="Effects" /> and <see cref="Faults" />.</param>
/// <param name="Availability">Where it appears; none for an item variant that only comes from wrecks.</param>
/// <param name="Price">Its fixed market price in Scrip, or null for one by <paramref name="PriceFactor" />.</param>
/// <param name="PriceFactor">What the base item's market price is multiplied by, or null for a fixed <paramref name="Price" />.</param>
public sealed record ItemVariant(
    string Id,
    string Item,
    string Name,
    IReadOnlyList<string> TraitIds,
    IReadOnlyCollection<ItemVariantAvailability> Availability,
    int? Price,
    double? PriceFactor)
{
    /// <summary>The identifier it has as an item.</summary>
    public string Key => ItemKey.Of(Id);

    /// <summary>The effects of its own, apart from its traits'.</summary>
    public IReadOnlyList<TraitEffect> Effects { get; init; } = [];

    /// <summary>Its traits, looked up by <see cref="Checked" />; none until then.</summary>
    public IReadOnlyList<Trait> Traits { get; init; } = [];

    /// <summary>How a weapon's item variant jams and overheats; <see cref="WeaponFaults.None" /> for one that doesn't, and for a module's.</summary>
    public WeaponFaults Faults { get; init; } = WeaponFaults.None;

    /// <summary>What a module's item variant sets in place of its base module's values; <see cref="ModuleSettings.None" /> for a weapon's.</summary>
    public ModuleSettings Module { get; init; } = ModuleSettings.None;

    /// <summary>A weapon's item variant's autoloader, or null for one without.</summary>
    public WeaponAutoloader? Autoloader { get; init; }

    /// <summary>Its own effects, then those of its traits; those of one kind combine (<see cref="TraitRules" />).</summary>
    public IReadOnlyList<TraitEffect> AllEffects => Effects.Concat(Traits.SelectMany(trait => trait.Effects)).ToList();

    /// <summary>The card keywords of its rules: the autoloader's, the faults', then a module's uniqueness.</summary>
    public IReadOnlyList<CardKeyword> Keywords => (Autoloader?.Keywords ?? []).Concat(Faults.Keywords).Concat(Module.Keywords).ToList();

    /// <summary>The stat rows for the player: one per kind of its own effects, one per trait, then the autoloader's.</summary>
    public IReadOnlyList<StatRow> Rows =>
        ItemEffectText.Rows(Effects).Concat(Traits.Select(trait => new StatRow(trait.Name, trait.Summary))).Concat(Autoloader?.Rows ?? []).ToList();

    /// <summary>
    ///     The rows of its card, the names' tooltips from <paramref name="book" />: a row per keyword of its rules that the
    ///     book defines, its name and value the keyword's, then its <see cref="Rows" />.
    /// </summary>
    public IReadOnlyList<CardRow> CardRows(CardKeywordBook book) =>
        KeywordRows(book).Concat(StatRows(Rows, book)).ToList();

    /// <summary>
    ///     The rows of its card that no stat's own row shows, the names' tooltips from <paramref name="book" />: those of its
    ///     rules' keywords, those of its own effects of other kinds than <paramref name="shown" />, whose changes stand on the
    ///     rows of the stats they change (<see cref="StatChange" />), and the autoloader's.
    /// </summary>
    public IReadOnlyList<CardRow> SpecialRows(CardKeywordBook book, IReadOnlyCollection<TraitEffectKind> shown) =>
        KeywordRows(book).Concat(StatRows(ItemEffectText.Rows(Effects.Where(effect => !shown.Contains(effect.Kind))).Concat(Autoloader?.Rows ?? []), book)).ToList();

    private IEnumerable<CardRow> KeywordRows(CardKeywordBook book) =>
        Keywords.Select(book.Resolve).Where(text => text != null).Select(text => new CardRow(text!.Name, text.Value, text, true));

    private static IEnumerable<CardRow> StatRows(IEnumerable<StatRow> rows, CardKeywordBook book) =>
        rows.Select(row => new CardRow(row.Name, row.Value, row.Keyword == null ? null : book.Resolve(new CardKeyword(row.Keyword)), Kind: row.Kind));

    /// <summary>True if the item variant appears in <paramref name="place" />.</summary>
    public bool AppearsIn(ItemVariantAvailability place) => Availability.Contains(place);

    /// <summary>The item variant as a game item: what <paramref name="baseItem" /> is, under its own <see cref="Key" />.</summary>
    public ContentItem AsContent(ContentItem baseItem) =>
        baseItem with { Guid = Key, Base = baseItem.Guid, Uniqueness = Module.Uniqueness ?? baseItem.Uniqueness };

    /// <summary>
    ///     Checks the item variant against <paramref name="content" />: its base must be a weapon or module that isn't a
    ///     support item (<paramref name="isSupport" />, by identifier), each of its effects one for what the base is, each of its
    ///     traits one in <paramref name="traits" /> for it, the base of one with <see cref="Faults" /> or an
    ///     <see cref="Autoloader" /> a weapon and that of one with <see cref="Module" /> settings a module. Returns the
    ///     item variant with its <see cref="Traits" /> and its base's identifier spelt as the game spells it, or null with
    ///     the problems found.
    /// </summary>
    public ItemVariant? Checked(ContentCatalog content, TraitBook traits, Func<string, bool> isSupport, out IReadOnlyList<string> problems)
    {
        var where = $"Item variant '{Id}'";
        var errors = new List<string>();
        problems = errors;
        if (!content.TryGet(Item, out var item))
            errors.Add($"{where}: unknown item '{Item}'");
        else if (item.Kind is not (ContentKind.Equipment or ContentKind.Module))
            errors.Add($"{where}: '{item.Guid}' is not a weapon or module");
        else if (isSupport(item.Guid))
            errors.Add($"{where}: '{item.Guid}' is a support item");
        if (errors.Count > 0)
            return null;

        var target = item.Kind == ContentKind.Equipment ? TraitTarget.Weapon : TraitTarget.Module;
        var resolved = TraitIds.Select(id => traits.Find(id, target, $"{target.Name()} variant", where, errors)).ToList();
        errors.AddRange(Effects.Select(effect => effect.Kind).Where(kind => !kind.AppliesTo(target)).Distinct()
            .Select(kind => $"{where}: a {target.Name()} variant doesn't take the effect kind '{kind.Name()}'"));
        if (target == TraitTarget.Module && Faults != WeaponFaults.None)
            errors.Add($"{where}: a module variant doesn't take jam or heat");
        if (target == TraitTarget.Module && Autoloader != null)
            errors.Add($"{where}: a module variant doesn't take an autoloader");
        if (target == TraitTarget.Weapon && !Module.IsNone)
            errors.Add($"{where}: a weapon variant doesn't take modifiers, weight or uniqueness");
        return errors.Count == 0 ? this with { Item = item.Guid, Traits = resolved.Select(trait => trait!).ToList() } : null;
    }
}
