using System.Collections.Generic;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Core.Scenarios;

/// <summary>A number of one item kept in stock.</summary>
/// <param name="Item">Identifier of the item.</param>
/// <param name="Count">How many are in stock.</param>
public sealed record GearStock(string Item, int Count);

/// <summary>A unit as data: its name, chassis, condition and fitted loadout, and the variant it is built as.</summary>
/// <param name="Name">The unit's name; empty for a unit of a variant named after it once resolved (<see cref="Of" />).</param>
/// <param name="Chassis">Identifier of the chassis; empty for a unit of a variant not yet resolved (<see cref="Of" />).</param>
/// <param name="Condition">Structural integrity as a fraction of full, above 0 and at most 1.</param>
/// <param name="Weapons">Fitted weapons by mount.</param>
/// <param name="Modules">Fitted modules by mount and slot.</param>
/// <param name="Variant">Id of the variant the unit is built as, or null for none.</param>
/// <param name="Changes">How its chassis differs from the stock chassis, as its variant has it; null for none.</param>
/// <param name="Requires">The modded items the unit needs (<see cref="ModRequirement" />); null for none.</param>
public sealed record UnitSpec(
    string Name,
    string Chassis,
    double Condition,
    IReadOnlyList<WeaponFit> Weapons,
    IReadOnlyList<ModuleFit> Modules,
    string? Variant = null,
    ChassisChanges? Changes = null,
    IReadOnlyList<string>? Requires = null)
{
    /// <summary>The modded items the unit needs.</summary>
    public IReadOnlyList<string> Requires { get; init; } = Requires ?? [];

    /// <summary>The fitted weapons, and modules as a loadout, with the default weapon grouping.</summary>
    public UnitLoadout Loadout => new(Weapons, Modules, []);

    /// <summary>
    ///     This unit built as <paramref name="variant" />: its chassis, loadout and chassis changes, and its id; named after the
    ///     variant if it has no name of its own.
    /// </summary>
    public UnitSpec Of(Variant variant) => this with
    {
        Name = Name == "" ? variant.Name : Name,
        Chassis = variant.Chassis,
        Weapons = variant.Loadout.Weapons,
        Modules = variant.Loadout.Modules,
        Variant = variant.Id,
        Changes = variant.Changes
    };
}
