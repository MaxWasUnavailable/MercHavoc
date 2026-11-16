using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Squads;
using Pathfinding;
using UnityEngine;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     One of the game's support pod strikes (a <see cref="StrikeHandler" /> prefab whose strike is a
///     <see cref="DropPodHandler" /> pod) as loaded in the current scene.
/// </summary>
[Feature(SquadDrop.FeatureName)]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._strikePrefabs))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._delay))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._indicatorMaxSize))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._indicatorMinSize))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._content))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._openDelay))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._collisionLayers))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._collisionRadius))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler.OnOpen))]
internal sealed class PodStrike
{
    // The support pod strike drops come down with; any other pod strike stands in if it is missing.
    private const string PreferredStrike = "SingleDropPod_Turret_HMGTurret";

    // How far a spot may lie from the A* graph's nearest walkable point and still count as walkable ground.
    private const float WalkableTolerance = 1f;

    private PodStrike(StrikeHandler strike, DropPodHandler pod)
    {
        Strike = strike;
        Pod = pod;
    }

    public StrikeHandler Strike { get; }

    public DropPodHandler Pod { get; }

    /// <summary>The pod's timing: its fall is the strike's delay, then it opens after its open delay.</summary>
    public DropPlan Plan => new(Strike._delay, Pod._openDelay);

    /// <summary>The preferred pod strike, another one if it is missing, or null if none is loaded.</summary>
    public static PodStrike? Find()
    {
        var strikes = Resources.FindObjectsOfTypeAll<StrikeHandler>()
            .Where(s => !s.gameObject.scene.IsValid() && s.transform.parent == null && s._strikePrefabs != null)
            .Select(s => (strike: s, pod: s._strikePrefabs.Where(p => p != null).Select(p => p.GetComponent<DropPodHandler>()).FirstOrDefault(p => p != null)))
            .Where(s => s.pod != null)
            .OrderBy(s => s.strike.name == PreferredStrike ? 0 : 1)
            .ThenBy(s => s.strike.name, StringComparer.Ordinal)
            .ToList();
        return strikes.Count == 0 ? null : new PodStrike(strikes[0].strike, strikes[0].pod);
    }

    /// <summary>
    ///     The size of the pod's shell: the larger side of the sprites its <see cref="DropPodHandler.OnOpen" /> switches
    ///     off as it opens; 0 if it has none.
    /// </summary>
    public float PodSize()
    {
        var open = Pod.OnOpen;
        return Enumerable.Range(0, open.GetPersistentEventCount())
            .Where(i => open.GetPersistentMethodName(i) == "set_enabled")
            .Select(i => open.GetPersistentTarget(i) as SpriteRenderer)
            .Where(r => r != null && r.sprite != null)
            .Select(r => Vector3.Scale(r!.sprite.bounds.size, r.transform.lossyScale))
            .Select(size => Mathf.Max(size.x, size.y))
            .DefaultIfEmpty(0f)
            .Max();
    }

    /// <summary>
    ///     The size of what <paramref name="prefabs" /> spawn, before they are spawned: the larger side of their largest
    ///     sprite; 0 if they have none.
    /// </summary>
    public static float CargoSize(IEnumerable<GameObject> prefabs) =>
        prefabs.SelectMany(p => p.GetComponentsInChildren<SpriteRenderer>())
            .Where(r => r.enabled && r.sprite != null)
            .Select(r => Vector3.Scale(r.sprite.bounds.size, r.transform.lossyScale))
            .Select(size => Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y)))
            .DefaultIfEmpty(0f)
            .Max();

    /// <summary>
    ///     The radius a pod of <paramref name="scale" /> carrying units of <paramref name="cargoSize" /> needs clear: the
    ///     pod's own open check scaled, or half the cargo, whichever is larger.
    /// </summary>
    public float Clearance(float scale, float cargoSize) => Mathf.Max(Pod._collisionRadius * scale, cargoSize / 2f);

    /// <summary>
    ///     True when a pod can land on <paramref name="spot" />: walkable ground on the scene's A* graph, with nothing the
    ///     pod's open check looks for (<see cref="DropPodHandler._collisionLayers" />) within <paramref name="clearance" />.
    /// </summary>
    public bool CanLand(Vector2 spot, float clearance)
    {
        if (AstarPath.active != null)
        {
            var nearest = AstarPath.active.GetNearest(spot, NearestNodeConstraint.Walkable);
            if (nearest.node == null || Vector2.Distance(nearest.position, spot) > WalkableTolerance)
                return false;
        }

        return Physics2D.OverlapCircle(spot, clearance, Pod._collisionLayers) == null;
    }
}
