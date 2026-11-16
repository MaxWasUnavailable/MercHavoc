using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>What a hit on a sectioned vehicle damages.</summary>
public enum HitRoute
{
    /// <summary>
    ///     The hit is applied as the game applies it: a section hit damages the section and the vehicle, a hull hit the
    ///     vehicle and, by their shares, the sections that share hull hits.
    /// </summary>
    Full,

    /// <summary>The hit damages only the section it landed on, not the vehicle's pooled health.</summary>
    SectionOnly,

    /// <summary>The hull hit damages only the sections that share hull hits, by their shares, not the vehicle's pooled health.</summary>
    HullShareOnly,

    /// <summary>The hit is dropped.</summary>
    Skip
}

/// <summary>
///     Keeps an explosion from damaging one vehicle's pooled health more than once. The game deals an explosion's damage
///     once per hit handler it overlaps, and a sectioned vehicle has one or more for its hull and one per section with a
///     hitbox. Within an explosion (between <see cref="Begin" /> and <see cref="End" />, which may nest) the first hit on
///     a vehicle is applied in full; later hits on its sections damage only the section; the first hull hit after a
///     section hit gives only the hull share, so the sections that share hull hits get it once; later hull hits are
///     dropped.
/// </summary>
public sealed class ExplosionHitFilter
{
    // Per open explosion, innermost last, whether each vehicle it hit has had its hull share; null until it hits a vehicle with sections.
    private readonly List<Dictionary<object, bool>?> _explosions = [];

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

    /// <summary>What a hit on <paramref name="vehicle" />, on one of its sections or its hull, damages.</summary>
    public HitRoute Route(object vehicle, bool sectionHit)
    {
        if (_explosions.Count == 0)
            return HitRoute.Full;
        var hit = _explosions[_explosions.Count - 1] ??= [];
        if (!hit.TryGetValue(vehicle, out var hullShared))
        {
            hit[vehicle] = !sectionHit;
            return HitRoute.Full;
        }

        if (sectionHit)
            return HitRoute.SectionOnly;
        if (hullShared)
            return HitRoute.Skip;
        hit[vehicle] = true;
        return HitRoute.HullShareOnly;
    }
}
