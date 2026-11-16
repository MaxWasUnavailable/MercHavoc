using System.Collections.Generic;

namespace MercHavoc.Core.Units;

/// <summary>A modifier a weapon mount applies to the weapon on it.</summary>
/// <param name="Type">The game's name of the modifier type, such as <c>ReloadSpeed</c>.</param>
/// <param name="Amount">The modifier's amount.</param>
public sealed record MountModifierSpec(string Type, double Amount);

/// <summary>A weapon mount or support slot: the item sizes and types it takes, and the modifiers it applies.</summary>
/// <param name="Sizes">The item sizes it takes, by the game's size name.</param>
/// <param name="Types">The item types it takes, by the game's type name.</param>
/// <param name="Modifiers">The modifiers it applies to its weapon; null for none.</param>
public sealed record EquipmentMountSpec(IReadOnlyList<string> Sizes, IReadOnlyList<string> Types, IReadOnlyList<MountModifierSpec>? Modifiers = null)
{
    /// <summary>The modifiers it applies to its weapon.</summary>
    public IReadOnlyList<MountModifierSpec> Modifiers { get; init; } = Modifiers ?? [];
}

/// <summary>A module mount: its type, its number of slots and the module types it takes.</summary>
/// <param name="Slots">The number of slots; a module fills as many as its slot cost, from its anchor slot on.</param>
/// <param name="Types">The module types it takes, by the game's type name; empty takes any.</param>
/// <param name="MountType">The game's name of the mount type, such as <c>Body</c>, which decides <paramref name="Types" />.</param>
public sealed record ModuleMountSpec(int Slots, IReadOnlyList<string> Types, string MountType = "");

/// <summary>What a chassis can fit: its weapon mounts, module mounts and support slots, each by index.</summary>
/// <param name="Weapons">The weapon mounts.</param>
/// <param name="Modules">The module mounts.</param>
/// <param name="Supports">The support slots.</param>
public sealed record ChassisMounts(
    IReadOnlyList<EquipmentMountSpec> Weapons,
    IReadOnlyList<ModuleMountSpec> Modules,
    IReadOnlyList<EquipmentMountSpec> Supports)
{
    /// <summary>A chassis with nothing to fit anything to.</summary>
    public static ChassisMounts None { get; } = new([], [], []);
}
