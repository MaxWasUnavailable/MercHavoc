using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Core.Comms;

/// <summary>The names comms lines call units and squadmates by: a variant by its <see cref="Variant.ShortName" />, anything else by the name it has.</summary>
public static class CommsNames
{
    /// <summary>
    ///     What a line calls <paramref name="unit" />: its variant's short name while it still has the variant's name, else
    ///     the name it was given.
    /// </summary>
    public static string Unit(UnitInstance unit, VariantBook variants) =>
        unit.Variant != null && variants.Find(unit.Variant) is { } variant && unit.Name == variant.Name ? variant.ShortName : unit.Name;

    /// <summary>What a squadmate in <paramref name="unit" /> speaks as: the callsign of its <paramref name="pilot" />, or the unit's name for the base crew.</summary>
    public static string Speaker(UnitInstance unit, Pilot? pilot, VariantBook variants) => pilot?.Callsign ?? Unit(unit, variants);

    /// <summary>What a line calls the destroyed enemy <paramref name="kill" />: its variant's short name for an enemy vehicle built from one, else its name.</summary>
    public static string Kill(Kill kill, VariantBook variants) =>
        kill is VehicleKill { Wreck.Variant: { } id } && variants.Find(id) is { } variant ? variant.ShortName : kill.Name;
}
