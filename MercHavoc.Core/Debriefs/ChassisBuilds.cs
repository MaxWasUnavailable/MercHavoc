using System;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Core.Debriefs;

/// <summary>
///     What chassis pieces build, and the names they are shown by: pieces of a variant build a bare unit of it, other
///     pieces the plain chassis. Pieces of a variant <see cref="Variants" /> lacks build the plain chassis.
/// </summary>
/// <param name="Variants">The variants pieces may be of.</param>
/// <param name="ChassisName">The name of a chassis by its identifier.</param>
public sealed record ChassisBuilds(VariantBook Variants, Func<string, string> ChassisName)
{
    /// <summary>The variant <paramref name="piece" /> builds, or null for the plain chassis.</summary>
    public Variant? VariantOf(ChassisPiece piece) => piece.Variant == null ? null : Variants.Find(piece.Variant);

    /// <summary>The name <paramref name="piece" /> is shown by: its variant's designation, else its chassis's name.</summary>
    public string NameOf(ChassisPiece piece) => VariantOf(piece)?.Designation ?? ChassisName(piece.Chassis);
}
