using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Core.Variants;

/// <summary>Where a variant appears.</summary>
public enum VariantAvailability
{
    /// <summary>The market sells it as a unit.</summary>
    Market,

    /// <summary>Starting scenarios may name it for their units.</summary>
    Scenarios
}

/// <summary>A named build of a chassis: the chassis with a loadout fitted, and where it appears.</summary>
/// <param name="Id">Stable identifier, recorded on units of the variant.</param>
/// <param name="Designation">The variant's designation, such as the chassis name and a pattern number.</param>
/// <param name="Nickname">An optional nickname shown after the designation.</param>
/// <param name="Chassis">Identifier of the chassis.</param>
/// <param name="Loadout">The items a unit of the variant comes with.</param>
/// <param name="Availability">Where the variant appears.</param>
/// <param name="Price">A fixed market price that replaces the derived one; 0 keeps it off the market.</param>
public sealed record Variant(
    string Id,
    string Designation,
    string? Nickname,
    string Chassis,
    UnitLoadout Loadout,
    IReadOnlyCollection<VariantAvailability> Availability,
    int? Price = null)
{
    /// <summary>The display name: the designation, with the nickname in quotes after it.</summary>
    public string Name => Nickname == null ? Designation : $"{Designation} \"{Nickname}\"";

    /// <summary>True if the variant appears in <paramref name="place" />.</summary>
    public bool AppearsIn(VariantAvailability place) => Availability.Contains(place);

    /// <summary>
    ///     Checks the variant's item references against <paramref name="content" />: the chassis must exist and be a
    ///     chassis, and the loadout must fit its mounts (<see cref="LoadoutCheck" />). Returns the problems found.
    /// </summary>
    public IReadOnlyList<string> Validate(ContentCatalog content)
    {
        var where = $"Variant '{Id}'";
        if (!content.TryGet(Chassis, out var chassis))
            return [$"{where}: unknown chassis '{Chassis}'"];
        if (chassis.Kind != ContentKind.Vehicle)
            return [$"{where}: '{Chassis}' is not a chassis"];
        return LoadoutCheck.Problems(Loadout, chassis.Mounts ?? ChassisMounts.None, content, where);
    }
}
