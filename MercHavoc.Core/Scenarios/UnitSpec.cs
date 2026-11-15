using System.Collections.Generic;

namespace MercHavoc.Core.Scenarios;

/// <summary>A weapon on a weapon mount.</summary>
/// <param name="Mount">Index of the chassis's weapon mount.</param>
/// <param name="Item">Identifier of the weapon.</param>
public sealed record WeaponFit(int Mount, string Item);

/// <summary>A module in a module mount.</summary>
/// <param name="Mount">Index of the chassis's module mount.</param>
/// <param name="Slot">The mount slot the module is anchored at.</param>
/// <param name="Item">Identifier of the module.</param>
public sealed record ModuleFit(int Mount, int Slot, string Item);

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
    IReadOnlyList<ModuleFit> Modules);
