namespace MercHavoc.Damage.Core;

/// <summary>
///     How a hit on a section's hitbox divides between the section and the vehicle's pooled health: the pooled shield
///     takes the hit first; of what passes it, an intact section takes all but its pass-through share, which reaches the
///     pooled health; a destroyed section passes the whole hit.
/// </summary>
/// <param name="Section">The damage the section takes.</param>
/// <param name="Hull">The damage the vehicle's pooled health takes: its shield first, then armor and health.</param>
public readonly record struct SectionHitSplit(double Section, double Hull)
{
    /// <summary>
    ///     Splits a hit of <paramref name="damage" /> on a section that passes <paramref name="passThrough" /> of a hit
    ///     through, behind the vehicle's pooled <paramref name="shield" />.
    /// </summary>
    public static SectionHitSplit Of(double damage, double passThrough, bool sectionDestroyed, PooledShield shield = default)
    {
        if (sectionDestroyed)
            return new SectionHitSplit(0, damage);
        var passed = shield.Passed(damage);
        return new SectionHitSplit(passed * (1 - passThrough), damage - passed + passed * passThrough);
    }
}
