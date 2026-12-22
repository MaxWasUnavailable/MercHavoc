using System;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The shells guns drop on protect sites (<see cref="ForceOrder.Shell" />): copies of the game's single mortar strike, its
///     target indicator on the ground while the shell falls (<see cref="GunFire.FallSeconds" />), whose blast
///     (<see cref="GunFire.Blast" />) hurts the player's side only.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._strikePrefabs))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._delay))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._radius))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._indicatorMaxSize))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._indicatorMinSize))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionDamage))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionRadius))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._damageLayerMask))]
internal static class SiteShells
{
    // The game's strike of one mortar shell.
    private const string Strike = "SingleMortar";

    // The layer of the player's side.
    private const int PlayerLayers = 1 << 6;

    // How much larger than the mortar's the target indicator is.
    private const float IndicatorScale = 3f;

    // Seconds a strike and its templates are kept after the shell has landed.
    private const float SpareSeconds = 4f;

    private static StrikeHandler? _source;
    private static bool _missing;

    /// <summary>Drops a shell that deals <paramref name="damage" /> within <see cref="GunFire.Scatter" /> of <paramref name="at" />.</summary>
    public static void Fall(Vector2 at, int damage)
    {
        try
        {
            if (Source() is not { } source)
                return;
            var templates = new GameObject("MercHavoc site shell templates");
            templates.SetActive(false);
            var blast = Object.Instantiate(source._strikePrefabs[0], templates.transform);
            foreach (var explosion in blast.GetComponentsInChildren<ExplosionHandler>(true))
            {
                explosion._explosionDamage = damage;
                explosion._explosionRadius = GunFire.Blast;
                explosion._damageLayerMask = PlayerLayers;
            }

            var strike = Object.Instantiate(source, templates.transform);
            strike.name = "MercHavoc site shell";
            strike.transform.position = at;
            strike._strikePrefabs = [blast];
            strike._delay = GunFire.FallSeconds;
            strike._radius = GunFire.Scatter;
            strike._indicatorMaxSize *= IndicatorScale;
            strike._indicatorMinSize *= IndicatorScale;
            strike.transform.SetParent(null, true);
            Object.Destroy(strike.gameObject, GunFire.FallSeconds + SpareSeconds);
            Object.Destroy(templates, GunFire.FallSeconds + SpareSeconds);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not drop a shell on a site", e);
        }
    }

    // The loaded mortar strike, looked up once.
    private static StrikeHandler? Source()
    {
        if (_source != null || _missing)
            return _source;
        _source = Resources.FindObjectsOfTypeAll<StrikeHandler>()
            .FirstOrDefault(s => !s.gameObject.scene.IsValid() && s.transform.parent == null && s.name == Strike && s._strikePrefabs is { Length: > 0 });
        _missing = _source == null;
        if (_missing)
            MercHavocPlugin.Log.Warn($"No strike '{Strike}' is loaded; guns don't fire at the sites");
        return _source;
    }
}
