namespace MercHavoc.Damage.Core;

/// <summary>
///     How a hit on a section's hitbox divides between the section and the vehicle's pooled health: an intact section
///     takes all but its pass-through share, which reaches the pooled health; a destroyed section passes the whole hit.
/// </summary>
/// <param name="Section">The damage the section takes.</param>
/// <param name="Hull">The damage the vehicle's pooled health takes.</param>
public readonly record struct SectionHitSplit(double Section, double Hull)
{
    /// <summary>Splits a hit of <paramref name="damage" /> on a section that passes <paramref name="passThrough" /> of a hit through.</summary>
    public static SectionHitSplit Of(double damage, double passThrough, bool sectionDestroyed) =>
        sectionDestroyed ? new SectionHitSplit(0, damage) : new SectionHitSplit(damage * (1 - passThrough), damage * passThrough);
}
