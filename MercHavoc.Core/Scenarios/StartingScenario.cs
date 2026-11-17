using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Core.Scenarios;

/// <summary>How a new outfit begins: its funds in Scrip, its starter units and the gear it has in stock.</summary>
/// <param name="Id">Stable identifier, recorded in the slot of an outfit founded with it.</param>
/// <param name="Name">Display name.</param>
/// <param name="Blurb">One or two sentences for the New Game window.</param>
/// <param name="StartingFunds">Scrip the outfit starts with.</param>
/// <param name="Units">Starter units; the first is the one the outfit fields first.</param>
/// <param name="Gear">Items in stock beyond what the units carry.</param>
public sealed record StartingScenario(
    string Id,
    string Name,
    string Blurb,
    int StartingFunds,
    IReadOnlyList<UnitSpec> Units,
    IReadOnlyList<GearStock> Gear)
{
    /// <summary>
    ///     Checks the scenario's references against <paramref name="content" /> and <paramref name="variants" />: a
    ///     unit's variant must exist, appear in scenarios and be of the unit's chassis if it names one; each item must
    ///     exist, be of the kind its place needs, and fit the chassis's mounts as the variant changes them
    ///     (<see cref="LoadoutCheck" />). Returns the problems found.
    /// </summary>
    public IReadOnlyList<string> Validate(ContentCatalog content, VariantBook? variants = null) => Check(content, variants).Errors;

    /// <summary>
    ///     <see cref="Validate" /> and whether the scenario can be offered. It can't while a fixed unit is missing: the unit
    ///     requires a mod that isn't installed, or is built as a variant skipped for one. A unit that can't be offered isn't
    ///     checked further.
    /// </summary>
    public ScenarioCheck Check(ContentCatalog content, VariantBook? variants = null)
    {
        var errors = new List<string>();
        var unavailable = new List<string>();
        variants ??= VariantBook.Empty;
        foreach (var unit in Units)
            if (content.Missing(unit.Requires) is { Count: > 0 } missing)
                unavailable.Add($"Scenario '{Id}', unit '{unit.Name}': requires {string.Join(", ", missing)}, which isn't installed");
            else if (unit.Variant != null && variants.IsSkipped(unit.Variant))
                unavailable.Add($"Scenario '{Id}', unit '{unit.Name}': its variant '{unit.Variant}' is skipped for a missing mod");
            else
                ValidateUnit(unit, content.Allowing(unit.Requires.Concat(VariantRequires(unit, variants)).ToList()), variants, errors);

        foreach (var stock in Gear)
            if (!content.TryGet(stock.Item, out var item))
                errors.Add($"Scenario '{Id}', gear: unknown item '{stock.Item}'");
            else if (item.Kind == ContentKind.Vehicle)
                errors.Add($"Scenario '{Id}', gear: '{stock.Item}' is a chassis, not gear");

        return new ScenarioCheck(errors, unavailable);
    }

    /// <summary>
    ///     This scenario with each unit that names a variant built as it (<see cref="UnitSpec.Of" />), ready to found an
    ///     outfit with. Check it with <see cref="Validate" /> first.
    /// </summary>
    /// <exception cref="ArgumentException">A unit names a variant <paramref name="variants" /> doesn't have.</exception>
    public StartingScenario Resolve(VariantBook variants) =>
        this with
        {
            Units = Units.Select(unit => unit.Variant == null
                    ? unit
                    : unit.Of(variants.Find(unit.Variant) ?? throw new ArgumentException($"There is no variant '{unit.Variant}'", nameof(variants))))
                .ToList()
        };

    // A unit built as a variant may use what the variant requires.
    private static IReadOnlyList<string> VariantRequires(UnitSpec unit, VariantBook variants) =>
        unit.Variant == null ? [] : variants.Find(unit.Variant)?.Requires ?? [];

    private void ValidateUnit(UnitSpec unit, ContentCatalog content, VariantBook variants, List<string> errors)
    {
        var where = $"Scenario '{Id}', unit '{unit.Name}'";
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
    }
}

/// <summary>What checking a scenario found.</summary>
/// <param name="Errors">Problems in its references.</param>
/// <param name="Unavailable">Why it can't be offered, when a fixed unit is missing; each is info, not an error.</param>
public sealed record ScenarioCheck(IReadOnlyList<string> Errors, IReadOnlyList<string> Unavailable)
{
    /// <summary>True if no fixed unit is missing.</summary>
    public bool Offered => Unavailable.Count == 0;
}
