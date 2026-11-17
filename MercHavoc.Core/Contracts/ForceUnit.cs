using System;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The units a force spawn lists (<see cref="ForceSpawn.Groups" />) and a catalogue unit spawns
///     (<see cref="Factions.CatalogueUnit.Group" />): one of the game's unit group asset names, or a variant unit written
///     <c>variant:&lt;id&gt;</c>, which spawns the variant as an enemy-side player vehicle.
/// </summary>
public static class ForceUnit
{
    /// <summary>What a variant unit starts with.</summary>
    public const string VariantPrefix = "variant:";

    /// <summary>The unit of the variant <paramref name="id" />.</summary>
    public static string OfVariant(string id) => VariantPrefix + id;

    /// <summary>The variant id of <paramref name="unit" />, or null for a unit group.</summary>
    public static string? Variant(string unit) =>
        unit.StartsWith(VariantPrefix, StringComparison.Ordinal) ? unit.Substring(VariantPrefix.Length) : null;
}
