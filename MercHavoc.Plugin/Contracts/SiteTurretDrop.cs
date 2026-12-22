using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Drops a protect objective's turrets (<see cref="SiteTurrets" />) around its sites as mission fixtures: each comes
///     down as the game's turret support strike places it (<c>SingleDropPod_Turret_*</c>: target indicator, falling
///     shell, pod), from a copy whose turret takes no collision damage, so squadmates and enemies driving into it don't
///     wear it down. The turret is the pod's content as the game builds it: on the player's side (its hitbox on layer 6),
///     spotting and firing at enemy-side units (layer 9) by itself. It is no item: it has no
///     <see cref="Units.ComponentSystem.CoreComponent" />, so it scores nothing and leaves no salvage, and nothing of it
///     reaches the outfit.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._strikePrefabs))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._content))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._collisionLayers))]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._canTakeCollisionDamage))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.IsDead))]
internal static class SiteTurretDrop
{
    // The game's turret support strikes that fire at units; the S-LAPS strike's turret only shoots down projectiles.
    private static readonly string[] Strikes = ["SingleDropPod_Turret_HMGTurret", "SingleDropPod_Turret_MGTurret", "SingleDropPod_Turret_LaserTurret"];

    // The name the turrets' pods are given, for finding them again.
    private const string PodName = "MercHavoc site turret";

    // How far from the player's unit turrets keep, clear of the squadmates spawning around it; half of it where the rings
    // have no spot that far (SiteFixtures.NearerAvoidShare).
    private const float SquadClearance = 40f;

    // The radius a turret's spot must have clear of colliders.
    private const float SpotClearance = 3f;

    // Seconds the strike templates are kept for the strikes to instantiate their pods from.
    private const float TemplateSeconds = 10f;

    /// <summary>
    ///     Drops <paramref name="count" /> turrets around <paramref name="sites" />, clear of the squad around
    ///     <paramref name="player" /> and of where the contract's escort stops, their kinds and spread picked from a sequence seeded by <paramref name="seed" />;
    ///     logs what it dropped for objective <paramref name="objective" />; returns the turrets' spots.
    /// </summary>
    public static IReadOnlyList<Vector2> Drop(string objective, IReadOnlyList<Vector2> sites, int count, Vector2? player, string seed)
    {
        try
        {
            var strikes = Loaded();
            if (strikes.Count == 0)
            {
                MercHavocPlugin.Log.Warn($"Objective '{objective}': no turret support strike is loaded; its sites get no turrets");
                return [];
            }

            var random = SeededRandom.From($"{seed}/turrets");
            var layers = strikes.Select(s => (int)s.Pod._collisionLayers).Aggregate(0, (all, l) => all | l);
            var placed = SiteTurrets.Spots(sites.Select(ScenePlaces.ToVector).ToList(), count, random.Range(0, 99) / 100f,
                player is { } at ? [ScenePlaces.ToVector(at)] : [], SquadClearance, spot => GroundSpots.Refusal(new Vector2(spot.X, spot.Y), SpotClearance, layers),
                ContractRun.EscortSite is { } stop ? ScenePlaces.ToVector(stop) : null);
            var spots = placed.Spots;
            var templates = new GameObject("MercHavoc site turret templates");
            templates.SetActive(false);
            Object.Destroy(templates, TemplateSeconds);
            var dropped = spots.Select(spot => Call(random.Pick(strikes), new Vector2(spot.X, spot.Y), templates.transform)).ToList();
            MercHavocPlugin.Log.Info($"Objective '{objective}': dropping {dropped.Count} of {count} turret(s) around its sites: " +
                                     string.Join(", ", dropped));
            if (dropped.Count < count)
                MercHavocPlugin.Log.Warn($"Objective '{objective}': {count - dropped.Count} turret(s) found no spot; {placed.DescribeRefused()}");
            return spots.Select(s => new Vector2(s.X, s.Y)).ToList();
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Objective '{objective}': could not drop its turrets", e);
            return [];
        }
    }

    /// <summary>Where the site turrets in the loaded scene came down.</summary>
    public static IEnumerable<Vector2> Positions() => Pods().Select(p => (Vector2)p.transform.position);

    /// <summary>The site turrets in the loaded scene with their health, for the log and <c>dump-state</c>.</summary>
    public static string Status()
    {
        var turrets = Pods()
            .Select(p => p._content == null ? null : p._content.GetComponentInChildren<HealthHandler>(true))
            .ToList();
        if (turrets.Count == 0)
            return "none";
        var standing = turrets.Count(h => h != null && h.gameObject.activeInHierarchy && !h.IsDead);
        return $"{standing} of {turrets.Count} standing [" +
               string.Join(", ", turrets.Select(h => h == null ? "gone" : h.IsDead ? "destroyed" : $"{h._currentHealth:0}/{h._maxHealth:0}")) + "]";
    }

    private static IEnumerable<DropPodHandler> Pods() =>
        Object.FindObjectsByType<DropPodHandler>(FindObjectsSortMode.None).Where(p => p.name.StartsWith(PodName, StringComparison.Ordinal));

    // Calls a copy of the strike on spot, its pod's turret taking no collision damage; returns how it reads in the log.
    private static string Call((StrikeHandler Strike, DropPodHandler Pod) source, Vector2 spot, Transform templates)
    {
        var pod = Object.Instantiate(source.Pod.gameObject, templates);
        pod.name = $"{PodName} {source.Pod.name}";
        foreach (var hitbox in pod.GetComponentsInChildren<HitHandler>(true))
            hitbox._canTakeCollisionDamage = false;

        var strike = Object.Instantiate(source.Strike.gameObject, templates);
        strike.name = $"MercHavoc site turret strike {source.Strike.name}";
        strike.transform.position = spot;
        strike.GetComponent<StrikeHandler>()._strikePrefabs = [pod];
        strike.transform.SetParent(null, true);
        Object.Destroy(strike, TemplateSeconds);
        return $"{source.Pod.name} at ({spot.x:0}, {spot.y:0})";
    }

    // The loaded turret strikes with their pods.
    private static List<(StrikeHandler Strike, DropPodHandler Pod)> Loaded() =>
        Resources.FindObjectsOfTypeAll<StrikeHandler>()
            .Where(s => !s.gameObject.scene.IsValid() && s.transform.parent == null && Strikes.Contains(s.name) && s._strikePrefabs != null)
            .Select(s => (Strike: s, Pod: s._strikePrefabs.Where(p => p != null).Select(p => p.GetComponent<DropPodHandler>()).FirstOrDefault(p => p != null)))
            .Where(s => s.Pod != null && s.Pod._content != null)
            .OrderBy(s => Array.IndexOf(Strikes, s.Strike.name))
            .Select(s => (s.Strike, s.Pod!))
            .ToList();
}
