using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>What a hit on a sectioned vehicle damages.</summary>
public enum HitRoute
{
    /// <summary>The hit is applied as the game applies it: a section hit damages the section and the vehicle.</summary>
    Full,

    /// <summary>The hit damages only the section it landed on, not the vehicle's pooled health.</summary>
    SectionOnly,

    /// <summary>The hit is dropped.</summary>
    Skip
}

/// <summary>
///     Keeps an explosion from damaging one vehicle's pooled health more than once. The game deals an explosion's damage
///     once per hit handler it overlaps, and a sectioned vehicle has one for its hull and one per section. Within an
///     explosion (between <see cref="Begin" /> and <see cref="End" />, which may nest) the first hit on a vehicle is
///     applied in full; later hits on its sections damage only the section, and later hull hits are dropped.
/// </summary>
public sealed class ExplosionHitFilter
{
    // The vehicles each open explosion has hit, innermost last; null until the explosion hits a vehicle with sections.
    private readonly List<HashSet<object>?> _explosions = [];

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
        var innermost = _explosions.Count - 1;
        var hit = _explosions[innermost] ??= [];
        if (hit.Add(vehicle))
            return HitRoute.Full;
        return sectionHit ? HitRoute.SectionOnly : HitRoute.Skip;
    }
}
