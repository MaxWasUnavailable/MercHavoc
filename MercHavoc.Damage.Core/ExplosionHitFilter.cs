using System;
using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>What a hit on a sectioned vehicle damages.</summary>
public enum HitRoute
{
    /// <summary>
    ///     The hit is applied as the game applies it: a section hit is split between the section and the vehicle's pooled
    ///     health (<see cref="SectionHitSplit" />), a hull hit damages the pooled health and, by their shares, the sections
    ///     that share hull hits.
    /// </summary>
    Full,

    /// <summary>
    ///     The hit damages only the section it landed on, not the pooled health: by the section's part of the split of
    ///     <see cref="ExplosionHit.PassedShare" /> of the hit, the share that passed the vehicle's shield on its first hit.
    /// </summary>
    SectionOnly,

    /// <summary>
    ///     The hull hit is applied as a hull hit lowered to <see cref="ExplosionHit.PooledShare" /> of its damage: the
    ///     pooled health takes it, and the sections that share hull hits by their shares.
    /// </summary>
    HullRemainder,

    /// <summary>The hit is dropped.</summary>
    Skip
}

/// <summary>What a hit damages.</summary>
/// <param name="Route">How the hit is applied.</param>
/// <param name="PooledShare">On <see cref="HitRoute.HullRemainder" />, the share of the hit the pooled health takes; 0 on the other routes.</param>
/// <param name="PassedShare">On <see cref="HitRoute.SectionOnly" />, the share of the hit that passes the vehicle's shield; 1 on the other routes.</param>
public readonly record struct ExplosionHit(HitRoute Route, double PooledShare = 0, double PassedShare = 1);

/// <summary>
///     Keeps an explosion from damaging one vehicle's pooled health by more than one hit. The game deals an explosion's
///     damage once per hit handler it overlaps, and a sectioned vehicle has one or more for its hull and one per section
///     with a hitbox. Within an explosion (between <see cref="Begin" /> and <see cref="End" />, which may nest) the first
///     hit on a vehicle is applied in full, its pooled shield first; later hits on its sections damage only the section,
///     by what passed the shield on the first hit; the first hull hit after a section hit gives the pooled health the
///     rest of a hit (what passed the shield, less what the section hit passed through) and the sections that share hull
///     hits their hull hit, and is dropped if nothing is left; later hull hits are dropped.
/// </summary>
public sealed class ExplosionHitFilter
{
    // Per open explosion, innermost last, what each vehicle it hit has taken; null until it hits a vehicle with sections.
    private readonly List<Dictionary<object, Taken>?> _explosions = [];

    /// <summary>True while an explosion deals its damage.</summary>
    public bool InExplosion => _explosions.Count > 0;

    /// <summary>An explosion starts dealing its damage.</summary>
    public void Begin() => _explosions.Add(null);

    /// <summary>The innermost explosion is done.</summary>
    public void End()
    {
        if (_explosions.Count > 0)
            _explosions.RemoveAt(_explosions.Count - 1);
    }

    /// <summary>
    ///     What a hit on a section of <paramref name="vehicle" /> that passes <paramref name="passThrough" /> of a hit
    ///     through damages, where <paramref name="passed" /> of the hit passes the vehicle's shield.
    /// </summary>
    public ExplosionHit SectionHit(object vehicle, double passThrough, double passed = 1)
    {
        var hit = Current();
        if (hit == null)
            return new ExplosionHit(HitRoute.Full);
        if (hit.TryGetValue(vehicle, out var taken))
            return new ExplosionHit(HitRoute.SectionOnly, PassedShare: taken.Passed);
        hit[vehicle] = new Taken(1 - passed + passed * passThrough, false, passed);
        return new ExplosionHit(HitRoute.Full);
    }

    /// <summary>What a hit on the hull of <paramref name="vehicle" /> damages, where <paramref name="passed" /> of the hit passes the vehicle's shield.</summary>
    public ExplosionHit HullHit(object vehicle, double passed = 1)
    {
        var hit = Current();
        if (hit == null)
            return new ExplosionHit(HitRoute.Full);
        if (!hit.TryGetValue(vehicle, out var taken))
        {
            hit[vehicle] = new Taken(1, true, passed);
            return new ExplosionHit(HitRoute.Full);
        }

        if (taken.Hull)
            return new ExplosionHit(HitRoute.Skip);
        hit[vehicle] = taken with { Pooled = 1, Hull = true };
        var rest = 1 - taken.Pooled;
        return rest > 0 ? new ExplosionHit(HitRoute.HullRemainder, rest) : new ExplosionHit(HitRoute.Skip);
    }

    // The innermost explosion's vehicles, or null outside an explosion.
    private Dictionary<object, Taken>? Current() => _explosions.Count == 0 ? null : _explosions[_explosions.Count - 1] ??= [];

    // The share of a hit the vehicle's pooled health has taken in the explosion, whether its hull was hit, and the share
    // of the hit that passed its shield on the first hit.
    private readonly record struct Taken(double Pooled, bool Hull, double Passed);
}
