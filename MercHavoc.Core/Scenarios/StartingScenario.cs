using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Items;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Core.Scenarios;

/// <summary>
///     How a new outfit begins: its funds in Scrip, its starter units, the gear it has in stock and the damaged sections
///     of its base. Units, gear and sections are entries that are fixed or picks (<see cref="ScenarioPick{T}" />), drawn
///     when an outfit is founded (<see cref="Roll" />).
/// </summary>
/// <param name="Id">Stable identifier, recorded in the slot of an outfit founded with it.</param>
/// <param name="Name">Display name.</param>
/// <param name="Blurb">One or two sentences for the New Game screen.</param>
/// <param name="StartingFunds">Scrip the outfit starts with.</param>
/// <param name="Units">Starter unit entries; the first unit drawn is the one the outfit fields first.</param>
/// <param name="Gear">Entries of the items in stock beyond what the units carry.</param>
/// <param name="Damaged">Entries of the base's sections that start damaged, by id; none if left out.</param>
/// <param name="Pilots">The skills of the pilots the outfit is founded with; none if left out.</param>
public sealed record StartingScenario(
    string Id,
    string Name,
    string Blurb,
    int StartingFunds,
    IReadOnlyList<ScenarioPick<UnitSpec>> Units,
    IReadOnlyList<ScenarioPick<GearStock>> Gear,
    IReadOnlyList<ScenarioPick<string>>? Damaged = null,
    IReadOnlyList<PilotSkills>? Pilots = null)
{
    /// <summary>Entries of the base's sections that start damaged, by id.</summary>
    public IReadOnlyList<ScenarioPick<string>> Damaged { get; init; } = Damaged ?? [];

    /// <summary>The skills of the pilots the outfit is founded with.</summary>
    public IReadOnlyList<PilotSkills> Pilots { get; init; } = Pilots ?? [];

    /// <summary>True if an entry of the units, gear or damaged sections is a pick rather than fixed.</summary>
    public bool HasPicks => Units.Any(entry => !entry.IsFixed) || Gear.Any(entry => !entry.IsFixed) || Damaged.Any(entry => !entry.IsFixed);

    /// <summary>
    ///     Checks the scenario's references against <paramref name="content" /> and <paramref name="variants" />: every
    ///     unit option's variant must exist, appear in scenarios and be of the unit's chassis if it names one; each item must
    ///     exist, be of the kind its place needs, and fit the chassis's mounts as the variant changes them
    ///     (<see cref="LoadoutCheck" />); stock can't name mod items, and neither stock nor a unit's own loadout item variants.
    ///     Returns the problems found.
    /// </summary>
    public IReadOnlyList<string> Validate(ContentCatalog content, VariantBook? variants = null) => Check(content, variants).Errors;

    /// <summary>
    ///     <see cref="Validate" /> and whether the scenario can be offered. A unit option is missing when it requires a mod
    ///     that isn't installed, or is built as a variant skipped for one; a missing option isn't checked further. The
    ///     scenario can't be offered while a fixed unit is missing, or a pick has too few options left to draw from; a
    ///     pick's missing option is only left out (<see cref="ScenarioCheck.Skipped" />).
    /// </summary>
    public ScenarioCheck Check(ContentCatalog content, VariantBook? variants = null)
    {
        var errors = new List<string>();
        var unavailable = new List<string>();
        var skipped = new List<string>();
        variants ??= VariantBook.Empty;
        foreach (var (entry, index) in Units.Select((entry, index) => (entry, index)))
        {
            var left = 0;
            foreach (var option in entry.Options)
            {
                var where = entry.IsFixed ? $"Scenario '{Id}', unit '{Label(option.Value)}'" : $"{PickWhere("unit", index)}, option '{Label(option.Value)}'";
                if (Missing(option.Value, content, variants) is { } reason)
                {
                    (entry.IsFixed ? unavailable : skipped).Add($"{where}: {reason}");
                    continue;
                }

                left++;
                ValidateUnit(option.Value, where, content.Allowing(option.Value.Requires.Concat(VariantRequires(option.Value, variants)).ToList()), variants,
                    errors);
            }

            if (!entry.IsFixed && !entry.CanDrawFrom(left))
                unavailable.Add($"{PickWhere("unit", index)}: {left} of its {entry.Options.Count} options are installed, too few to draw {entry.Count}");
        }

        foreach (var (entry, index) in Gear.Select((entry, index) => (entry, index)))
        foreach (var option in entry.Options)
            ValidateGear(option.Value.Item, entry.IsFixed ? $"Scenario '{Id}', gear" : PickWhere("gear", index), content, errors);

        return new ScenarioCheck(errors, unavailable, skipped);
    }

    /// <summary>
    ///     This scenario ready to found an outfit with: each unit option that names a variant built as it
    ///     (<see cref="UnitSpec.Of" />), and the options missing for a mod <paramref name="content" /> doesn't have left out.
    ///     Check it with <see cref="Check" /> first.
    /// </summary>
    /// <exception cref="ArgumentException">A unit names a variant <paramref name="variants" /> doesn't have.</exception>
    public StartingScenario Resolve(ContentCatalog content, VariantBook variants) =>
        this with
        {
            Units = Units.Select(entry => entry with
                {
                    Options = entry.Options.Where(option => Missing(option.Value, content, variants) == null)
                        .Select(option => option with { Value = Build(option.Value, variants) })
                        .ToList()
                })
                .ToList()
        };

    /// <summary>
    ///     What an outfit founded with this scenario starts with: the entries drawn in file order, units first, then the gear
    ///     and the damaged sections, from one random sequence seeded with <paramref name="seed" />, so the same seed gives the same start.
    /// </summary>
    /// <exception cref="InvalidOperationException">A pick has too few options to draw from.</exception>
    public ScenarioRoll Roll(long seed)
    {
        var random = new SeededRandom(seed);
        var units = Units.Select(entry => (entry.IsFixed, Drawn: entry.Draw(random))).ToList();
        var gear = Gear.Select(entry => (entry.IsFixed, Drawn: entry.Draw(random))).ToList();
        var damaged = Damaged.Select(entry => (entry.IsFixed, Drawn: entry.Draw(random))).ToList();
        return new ScenarioRoll(seed,
            units.SelectMany(entry => entry.Drawn).ToList(),
            gear.SelectMany(entry => entry.Drawn).ToList(),
            units.Where(entry => !entry.IsFixed).SelectMany(entry => entry.Drawn).ToList(),
            gear.Where(entry => !entry.IsFixed).SelectMany(entry => entry.Drawn).ToList(),
            damaged.SelectMany(entry => entry.Drawn).ToList(),
            damaged.Where(entry => !entry.IsFixed).SelectMany(entry => entry.Drawn).ToList());
    }

    private string PickWhere(string list, int index) => $"Scenario '{Id}', {list} pick #{index + 1}";

    private static string Label(UnitSpec unit) => unit.Name != "" ? unit.Name : unit.Variant ?? unit.Chassis;

    // Why a unit can't be fielded with the installed mods, or null if it can.
    private static string? Missing(UnitSpec unit, ContentCatalog content, VariantBook variants) =>
        content.Missing(unit.Requires) is { Count: > 0 } missing ? $"requires {string.Join(", ", missing)}, which isn't installed"
        : unit.Variant != null && variants.IsSkipped(unit.Variant) ? $"its variant '{unit.Variant}' is skipped for a missing mod"
        : null;

    private static UnitSpec Build(UnitSpec unit, VariantBook variants) =>
        unit.Variant == null
            ? unit
            : unit.Of(variants.Find(unit.Variant) ?? throw new ArgumentException($"There is no variant '{unit.Variant}'", nameof(variants)));

    // A unit built as a variant may use what the variant requires.
    private static IReadOnlyList<string> VariantRequires(UnitSpec unit, VariantBook variants) =>
        unit.Variant == null ? [] : variants.Find(unit.Variant)?.Requires ?? [];

    private static void ValidateUnit(UnitSpec unit, string where, ContentCatalog content, VariantBook variants, List<string> errors)
    {
        if (unit.Variant != null)
        {
            var variant = variants.Find(unit.Variant);
            if (variant == null)
                errors.Add($"{where}: unknown variant '{unit.Variant}'");
            else if (!variant.AppearsIn(VariantAvailability.Scenarios))
                errors.Add($"{where}: variant '{unit.Variant}' isn't available to scenarios");
            else if (unit.Chassis != "" && !string.Equals(unit.Chassis, variant.Chassis, StringComparison.OrdinalIgnoreCase))
                errors.Add($"{where}: variant '{unit.Variant}' is built on chassis '{variant.Chassis}', not '{unit.Chassis}'");
            else
                unit = unit.Of(variant);
            if (unit.Chassis == "")
                return;
        }

        ChassisMounts? mounts = null;
        if (!content.TryGet(unit.Chassis, out var chassis))
            errors.Add($"{where}: unknown chassis '{unit.Chassis}'");
        else if (chassis.Kind != ContentKind.Vehicle)
            errors.Add($"{where}: '{unit.Chassis}' is not a chassis");
        else
            mounts = (unit.Changes ?? ChassisChanges.None).Apply(chassis.Mounts ?? ChassisMounts.None);
        errors.AddRange(LoadoutCheck.Problems(unit.Loadout, mounts, content, where));
        if (unit.Variant == null)
            errors.AddRange(unit.Loadout.Items.Where(ItemKey.IsKey).Select(item => ItemVariantProblem(item, where)));
    }

    private static string ItemVariantProblem(string item, string where) => $"{where}: '{item}' is an item variant; a scenario can't name item variants";

    private static void ValidateGear(string item, string where, ContentCatalog content, List<string> errors)
    {
        if (ModRequirement.IsModId(item))
            errors.Add($"{where}: '{item}' is a mod item; stock can't name mod items");
        else if (ItemKey.IsKey(item))
            errors.Add(ItemVariantProblem(item, where));
        else if (!content.TryGet(item, out var found))
            errors.Add($"{where}: unknown item '{item}'");
        else if (found.Kind == ContentKind.Vehicle)
            errors.Add($"{where}: '{item}' is a chassis, not gear");
    }
}

/// <summary>What checking a scenario found.</summary>
/// <param name="Errors">Problems in its references.</param>
/// <param name="Unavailable">Why it can't be offered, when a fixed unit is missing or a pick can't be drawn; each is info, not an error.</param>
/// <param name="Skipped">The pick options left out because they are missing for a mod; each is info.</param>
public sealed record ScenarioCheck(IReadOnlyList<string> Errors, IReadOnlyList<string> Unavailable, IReadOnlyList<string>? Skipped = null)
{
    /// <summary>The pick options left out because they are missing for a mod.</summary>
    public IReadOnlyList<string> Skipped { get; init; } = Skipped ?? [];

    /// <summary>True if no fixed unit is missing and every pick can be drawn.</summary>
    public bool Offered => Unavailable.Count == 0;
}

/// <summary>What founding an outfit with a scenario gave it.</summary>
/// <param name="Seed">The seed of the draw.</param>
/// <param name="Units">Every starter unit, in the order the outfit gets them.</param>
/// <param name="Gear">Every item in stock.</param>
/// <param name="PickedUnits">The units of <paramref name="Units" /> that picks drew.</param>
/// <param name="PickedGear">The items of <paramref name="Gear" /> that picks drew.</param>
/// <param name="Damaged">The ids of the base's damaged sections.</param>
/// <param name="PickedDamaged">The sections of <paramref name="Damaged" /> that picks drew.</param>
public sealed record ScenarioRoll(
    long Seed,
    IReadOnlyList<UnitSpec> Units,
    IReadOnlyList<GearStock> Gear,
    IReadOnlyList<UnitSpec> PickedUnits,
    IReadOnlyList<GearStock> PickedGear,
    IReadOnlyList<string> Damaged,
    IReadOnlyList<string> PickedDamaged);
