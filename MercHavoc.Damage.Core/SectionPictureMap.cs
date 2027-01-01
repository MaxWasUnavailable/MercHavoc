using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>The section masks of each chassis's pictures, keyed by the game's vehicle identifier.</summary>
public sealed class SectionPictureMap
{
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<PictureKind, PictureMask>> _byChassis;

    /// <summary>A map of <paramref name="byChassis" />.</summary>
    public SectionPictureMap(IReadOnlyDictionary<string, IReadOnlyDictionary<PictureKind, PictureMask>> byChassis) => _byChassis = byChassis;

    /// <summary>A map without chassis.</summary>
    public static SectionPictureMap Empty { get; } = new(new Dictionary<string, IReadOnlyDictionary<PictureKind, PictureMask>>());

    /// <summary>The chassis with masks.</summary>
    public IEnumerable<string> Chassis => _byChassis.Keys;

    /// <summary>The mask of <paramref name="chassis" />'s <paramref name="kind" /> picture, or null if it has none.</summary>
    public PictureMask? For(string chassis, PictureKind kind) =>
        _byChassis.TryGetValue(chassis, out var pictures) && pictures.TryGetValue(kind, out var mask) ? mask : null;

    /// <summary>
    ///     The mask to tint <paramref name="chassis" />'s <paramref name="kind" /> picture of the given size by: its own, or
    ///     for a chassis without one (a vehicle mod's) one without sections, so that the whole picture is the hull; null if
    ///     its own is for a picture of another size.
    /// </summary>
    public PictureMask? MaskFor(string chassis, PictureKind kind, int width, int height)
    {
        var mask = For(chassis, kind) ?? new PictureMask(width, height, []);
        return mask.Fits(width, height) ? mask : null;
    }
}
