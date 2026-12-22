using System;
using System.Collections.Generic;
using System.Linq;
using Combat;
using UnityEngine;
using UnityEngine.Events;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The falling shell of a strike (<see cref="StrikeHandler._shellObject" />) as a rocket: it has the sprites and the trail of
///     a weapon's projectile, points along its flight, and leaves its trail behind as it lands, as the projectile does.
/// </summary>
internal sealed class RocketShell : MonoBehaviour
{
    private const string UiSortingLayer = "UI";

    private Vector3 _last;

    /// <summary>
    ///     Gives the shell of <paramref name="strike" />, a template, the look of <paramref name="projectile" />: its root's
    ///     children that hold a sprite in the world or a trail it leaves behind as it despawns.
    /// </summary>
    /// <exception cref="InvalidOperationException">The strike has no shell, or the projectile nothing to show.</exception>
    public static void Dress(StrikeHandler strike, GameObject projectile)
    {
        if (strike._shellObject == null)
            throw new InvalidOperationException($"{strike.name} has no shell");
        var trail = Trail(projectile);
        var parts = projectile.transform.Cast<Transform>()
            .Where(child => child.GetComponentsInChildren<ParticleEmitter>().Any(trail.Contains) ||
                            child.GetComponentsInChildren<SpriteRenderer>().Any(sprite => sprite.enabled && sprite.sortingLayerName != UiSortingLayer))
            .ToList();
        if (parts.Count == 0)
            throw new InvalidOperationException($"{projectile.name} has nothing to show");

        var shell = strike._shellObject.transform;
        strike.OnShellLand = new UnityEvent();
        for (var i = shell.childCount - 1; i >= 0; i--)
            DestroyImmediate(shell.GetChild(i).gameObject);
        foreach (var part in parts)
            Instantiate(part.gameObject, shell, false);
        shell.localScale = projectile.transform.localScale;
        shell.gameObject.AddComponent<RocketShell>();
    }

    // The emitters the projectile detaches as it despawns.
    private static HashSet<ParticleEmitter> Trail(GameObject projectile)
    {
        var despawn = projectile.TryGetComponent<GrenadeProjectileHandler>(out var grenade) ? grenade.OnDespawn
            : projectile.TryGetComponent<BasicProjectileHandler>(out var basic) ? basic.OnDespawn
            : null;
        return despawn == null
            ? []
            : Enumerable.Range(0, despawn.GetPersistentEventCount()).Select(despawn.GetPersistentTarget).OfType<ParticleEmitter>().ToHashSet();
    }

    private void Awake() => GetComponentInParent<StrikeHandler>().OnShellLand.AddListener(Land);

    private void OnEnable() => _last = transform.position;

    private void LateUpdate()
    {
        var flown = transform.position - _last;
        if (flown.sqrMagnitude > 0f)
            transform.right = flown;
        _last = transform.position;
    }

    private void Land()
    {
        foreach (var emitter in GetComponentsInChildren<ParticleEmitter>())
            emitter.DetachParticles();
    }
}
