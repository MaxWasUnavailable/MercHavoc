using System;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The units a force spawn lists (<see cref="ForceSpawn.Groups" />) and a catalogue unit spawns
///     (<see cref="Factions.CatalogueUnit.Group" />): one of the game's unit group asset names, a variant unit written
///     <c>variant:&lt;id&gt;</c>, which spawns the variant as an enemy-side player vehicle, or an imported unit written
///     <c>import:&lt;id&gt;</c>, a unit of another map (<see cref="Factions.UnitImport" />).
/// </summary>
public static class ForceUnit
{
    /// <summary>What a variant unit starts with.</summary>
    public const string VariantPrefix = "variant:";

    /// <summary>What an imported unit starts with.</summary>
    public const string ImportPrefix = "import:";

    /// <summary>The unit of the variant <paramref name="id" />.</summary>
    public static string OfVariant(string id) => VariantPrefix + id;

    /// <summary>The variant id of <paramref name="unit" />, or null for any other unit.</summary>
    public static string? Variant(string unit) =>
        unit.StartsWith(VariantPrefix, StringComparison.Ordinal) ? unit.Substring(VariantPrefix.Length) : null;

    /// <summary>The unit of the import <paramref name="id" />.</summary>
    public static string OfImport(string id) => ImportPrefix + id;

    /// <summary>The import id of <paramref name="unit" />, or null for any other unit.</summary>
    public static string? Import(string unit) =>
        unit.StartsWith(ImportPrefix, StringComparison.Ordinal) ? unit.Substring(ImportPrefix.Length) : null;
}
