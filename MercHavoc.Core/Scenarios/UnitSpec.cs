using System.Collections.Generic;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Scenarios;

/// <summary>A number of one item kept in stock.</summary>
/// <param name="Item">Identifier of the item.</param>
/// <param name="Count">How many are in stock.</param>
public sealed record GearStock(string Item, int Count);

/// <summary>A unit as data: its name, chassis, condition and fitted loadout.</summary>
/// <param name="Name">The unit's name.</param>
/// <param name="Chassis">Identifier of the chassis.</param>
/// <param name="Condition">Structural integrity as a fraction of full, above 0 and at most 1.</param>
/// <param name="Weapons">Fitted weapons by mount.</param>
/// <param name="Modules">Fitted modules by mount and slot.</param>
public sealed record UnitSpec(
    string Name,
    string Chassis,
    double Condition,
    IReadOnlyList<WeaponFit> Weapons,
    IReadOnlyList<ModuleFit> Modules)
{
    /// <summary>The fitted weapons and modules as a loadout, with the default weapon grouping.</summary>
    public UnitLoadout Loadout => new(Weapons, Modules, [], []);
}
