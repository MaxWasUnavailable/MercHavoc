using System;
using System.Linq;
using UnityEngine;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     One of the game's support pod strikes (a <see cref="StrikeHandler" /> prefab whose strike is a
///     <see cref="DropPodHandler" /> pod) as loaded in the current scene.
/// </summary>
internal sealed class PodStrike
{
    // The support pod strike the squad comes down with; any other pod strike stands in if it is missing.
    private const string PreferredStrike = "SingleDropPod_Turret_HMGTurret";

    private PodStrike(StrikeHandler strike, DropPodHandler pod)
    {
        Strike = strike;
        Pod = pod;
    }

    public StrikeHandler Strike { get; }

    public DropPodHandler Pod { get; }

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
}
