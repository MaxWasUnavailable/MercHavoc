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
    public IReadOnlyList<string> Validate(ContentCatalog content, VariantBook? variants = null)
    {
        var errors = new List<string>();
        foreach (var unit in Units)
            ValidateUnit(unit, content, variants ?? VariantBook.Empty, errors);

        foreach (var stock in Gear)
            if (!content.TryGet(stock.Item, out var item))
                errors.Add($"Scenario '{Id}', gear: unknown item '{stock.Item}'");
            else if (item.Kind == ContentKind.Vehicle)
                errors.Add($"Scenario '{Id}', gear: '{stock.Item}' is a chassis, not gear");

        return errors;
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
