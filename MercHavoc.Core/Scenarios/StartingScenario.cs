using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Scenarios;

/// <summary>How a new outfit begins: its funds in Scrip, its starter units and the gear it has in stock.</summary>
/// <param name="Id">Stable identifier, recorded in the slot of an outfit founded with it.</param>
/// <param name="Name">Display name.</param>
/// <param name="Blurb">One or two sentences for the slot picker.</param>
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
    ///     Checks the scenario's item references against <paramref name="content" />: each must exist, be of the kind its
    ///     place needs, and fit the chassis's mounts. Returns the problems found.
    /// </summary>
    public IReadOnlyList<string> Validate(ContentCatalog content)
    {
        var errors = new List<string>();
        foreach (var unit in Units)
            ValidateUnit(unit, content, errors);

        foreach (var chassis in Units.GroupBy(unit => unit.Chassis).Where(group => group.Count() > 1))
            errors.Add($"Scenario '{Id}': units {string.Join(", ", chassis.Select(unit => $"'{unit.Name}'"))} share chassis '{chassis.Key}', " +
                       "but the vehicle builder keeps one loadout per chassis");

        foreach (var stock in Gear)
            if (!content.TryGet(stock.Item, out var item))
                errors.Add($"Scenario '{Id}', gear: unknown item '{stock.Item}'");
            else if (item.Kind == ContentKind.Vehicle)
                errors.Add($"Scenario '{Id}', gear: '{stock.Item}' is a chassis, not gear");

        return errors;
    }

    private void ValidateUnit(UnitSpec unit, ContentCatalog content, List<string> errors)
    {
        var where = $"Scenario '{Id}', unit '{unit.Name}'";
        if (!content.TryGet(unit.Chassis, out var chassis))
            errors.Add($"{where}: unknown chassis '{unit.Chassis}'");
        else if (chassis.Kind != ContentKind.Vehicle)
            errors.Add($"{where}: '{unit.Chassis}' is not a chassis");

        var mounts = chassis is { Kind: ContentKind.Vehicle } ? chassis : null;
        foreach (var weapon in unit.Weapons)
            if (!content.TryGet(weapon.Item, out var item))
                errors.Add($"{where}: unknown weapon '{weapon.Item}'");
            else if (item.Kind != ContentKind.Equipment)
                errors.Add($"{where}: '{weapon.Item}' is not a weapon");
            else if (mounts != null && weapon.Mount >= mounts.WeaponMounts)
                errors.Add($"{where}: weapon mount {weapon.Mount} doesn't exist; the chassis has {mounts.WeaponMounts}");

        foreach (var module in unit.Modules)
            if (!content.TryGet(module.Item, out var item))
                errors.Add($"{where}: unknown module '{module.Item}'");
            else if (item.Kind != ContentKind.Module)
                errors.Add($"{where}: '{module.Item}' is not a module");
            else if (mounts != null && module.Mount >= mounts.ModuleMounts)
                errors.Add($"{where}: module mount {module.Mount} doesn't exist; the chassis has {mounts.ModuleMounts}");
    }
}
