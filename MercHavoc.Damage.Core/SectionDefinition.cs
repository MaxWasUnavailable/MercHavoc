namespace MercHavoc.Damage.Core;

/// <summary>A weapon-carrying section of a chassis: the weapon mounts below its root transform go down with it.</summary>
/// <param name="Name">The section's name, unique on its chassis (e.g. <c>arm-left</c>).</param>
/// <param name="Root">
///     Path of the section's root transform, matched against the end of the transform paths below the vehicle (see
///     <see cref="TransformPath.EndsWith" />).
/// </param>
/// <param name="StructureShare">The section's structure as a share of the vehicle's maximum health.</param>
/// <param name="ArmorShare">The section's armor as a share of the vehicle's maximum armor.</param>
/// <param name="HullShare">
///     For a section inside the hull outline (a turret), the share of the vehicle's hull hits that also strike the
///     section; such a section has no hitbox of its own. 0 for a section with its own hitbox.
/// </param>
/// <param name="PassThrough">
///     For a section with its own hitbox, the share of each hit on it that passes through to the vehicle's pooled
///     health; the section takes the rest (<see cref="SectionHitSplit" />).
/// </param>
public sealed record SectionDefinition(
    string Name,
    string Root,
    double StructureShare,
    double ArmorShare,
    double HullShare = 0,
    double PassThrough = SectionDefinition.DefaultPassThrough)
{
    /// <summary>The share of a hit on a section's hitbox that passes through to the pooled health unless the section map sets another.</summary>
    public const double DefaultPassThrough = 0.1;

    /// <summary>True if the section takes a share of the hull's hits instead of having its own hitbox.</summary>
    public bool SharesHullHits => HullShare > 0;
}
