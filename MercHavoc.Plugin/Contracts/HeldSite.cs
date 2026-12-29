using MercHavoc.Common.Requirements;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     A site of a protect objective: an object whose health is its <see cref="HealthHandler" />'s, if it has one, or the
///     unit an escort objective brought in, whose health is its core's and is lost with it. A unit's own
///     <see cref="HealthHandler" /> is that of its point defence.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.IsDead))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._currentHealth))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._maxHealth))]
internal sealed class HeldSite
{
    private readonly GameObject _site;
    private readonly HealthHandler? _health;
    private readonly CoreComponent? _core;

    private HeldSite(GameObject site, HealthHandler? health, CoreComponent? core)
    {
        _site = site;
        _health = health;
        _core = core;
    }

    /// <summary>The site that <paramref name="site" /> is.</summary>
    public static HeldSite Of(GameObject site) => new(site, site.GetComponentInChildren<HealthHandler>(), null);

    /// <summary>The site that the unit of <paramref name="escort" /> is, which can be gone.</summary>
    public static HeldSite? Of(EscortTarget escort)
    {
        var unit = escort.Target;
        return unit == null ? null : new HeldSite(unit, null, unit.GetComponentInParent<CoreComponent>(true));
    }

    /// <summary>True once it is gone, inactive or dead.</summary>
    public bool IsLost => _site == null || !_site.activeInHierarchy || (_health != null && _health.IsDead) || (_core != null && _core._onDeathInvoked);

    /// <summary>True while its object exists.</summary>
    public bool Exists => _site != null;

    /// <summary>Where it is.</summary>
    public Vector2 Position => _site.transform.position;

    /// <summary>How far it reaches from there.</summary>
    public float Reach => HullReach.Of(_site, Position, GroundSpots.Blocking);

    /// <summary>Its health at full; 0 without any.</summary>
    public float FullHealth => _core != null ? _core._maxHealth : _health != null ? _health._maxHealth : 0f;

    /// <summary>Its name and place.</summary>
    public override string ToString() => $"{_site.name} at ({Position.x:0}, {Position.y:0})";

    /// <summary>Its health left of its most, or "no health".</summary>
    public string Health => _core != null ? $"{_core._currentHealth:0}/{_core._maxHealth:0}"
        : _health != null ? $"{_health._currentHealth:0}/{_health._maxHealth:0}"
        : "no health";
}
