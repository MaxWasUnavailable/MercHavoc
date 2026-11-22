using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using AI.Units;
using Combat;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UI.TacRadar;
using Units.ComponentSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Places a protect objective's artillery pieces (<see cref="SiteArtillery" />) beyond its turrets as mission fixtures
///     on the player's side: copies of a HIVE unit group the mission scene loads, the Armed Response, whose artillery fires
///     from 30 to 125 units. A copy is moved to the player's side before its components wake (<see cref="UnitFlip" />), so
///     its detector looks for enemy-side units (layer 9) as far as its artillery reaches, its weapons aim and fire at them
///     and its projectiles and explosions hit only them (the game's artillery shell damages both sides); the enemies spot,
///     target and hit it as a unit on the player's side (layer 6). It holds its spot (<see cref="SiteArtilleryPiece" />).
///     What would count it as an enemy is removed before it wakes: its elimination score (elimination objectives and the AI
///     command's threat level), its mission reward and its HIVE radar dot. Its core is on the player's side, so its death is neither a kill nor
///     salvage (<see cref="Patches.CoreComponentPatch" />) and it is no enemy unit alive (<see cref="EnemyUnits" />); its
///     hitboxes take no collision damage and it deals none, so the squad driving into it harms neither. It belongs to no
///     sector and no force, and nothing of it reaches the outfit.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(UnitGroupData), nameof(UnitGroupData.Prefab))]
[RequiresMember(typeof(HitHandler), nameof(HitHandler._canTakeCollisionDamage))]
[RequiresMember(typeof(UnitWeaponHandler), nameof(UnitWeaponHandler._fireDistance))]
[RequiresMember(typeof(UnitDetector), nameof(UnitDetector._detectionRadius))]
[RequiresMember(typeof(UnitDetector), nameof(UnitDetector._detectionLayers))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._currentHealth))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._maxHealth))]
internal static class SiteArtilleryPieces
{
    // The HIVE unit groups whose units serve as artillery pieces, in order of preference.
    private static readonly string[] Groups = ["Haven_Reinforcement_ArmedResponse"];

    // The name the pieces are given, for the log.
    private const string PieceName = "MercHavoc site artillery";

    // How far from the player's unit pieces keep, clear of the squadmates spawning around it.
    private const float SquadClearance = 40f;

    // The radius a piece's spot must have clear of colliders.
    private const float SpotClearance = 6f;

    /// <summary>
    ///     Places <paramref name="count" /> artillery pieces around <paramref name="sites" />, clear of the
    ///     <paramref name="turrets" /> and of the squad around <paramref name="player" />, their spread picked from a
    ///     sequence seeded by <paramref name="seed" />; logs what it placed for objective <paramref name="objective" />.
    /// </summary>
    public static void Place(string objective, IReadOnlyList<Vector2> sites, int count, Vector2? player, IReadOnlyList<Vector2> turrets, string seed)
    {
        try
        {
            var loaded = ForceDirector.LoadedGroups();
            var prefab = Groups.Select(g => loaded.TryGetValue(g, out var data) ? data.Prefab : null).FirstOrDefault(p => p != null);
            if (prefab == null)
            {
                MercHavocPlugin.Log.Warn($"Objective '{objective}': no artillery unit group is loaded; its sites get no artillery");
                return;
            }

            var random = SeededRandom.From($"{seed}/artillery");
            var spots = SiteArtillery.Spots(sites.Select(ScenePlaces.ToVector).ToList(), count, random.Range(0, 99) / 100f,
                turrets.Select(ScenePlaces.ToVector).ToList(), player is { } at ? [ScenePlaces.ToVector(at)] : [], SquadClearance,
                spot => GroundSpots.Clear(new Vector2(spot.X, spot.Y), SpotClearance));
            var holder = new GameObject($"{PieceName} holder");
            holder.SetActive(false);
            try
            {
                var placed = spots.Select(spot => Spawn(prefab, new Vector2(spot.X, spot.Y), random.Range(0, 359), holder.transform)).ToList();
                MercHavocPlugin.Log.Info($"Objective '{objective}': placed {placed.Count} of {count} artillery piece(s) beyond its turrets: " +
                                         string.Join("; ", placed));
            }
            finally
            {
                Object.Destroy(holder);
            }
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Objective '{objective}': could not place its artillery", e);
        }
    }

    /// <summary>The artillery pieces in the loaded scene with their health, how far they moved and their artillery's shots.</summary>
    public static string Status()
    {
        var pieces = Object.FindObjectsByType<SiteArtilleryPiece>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (pieces.Length == 0)
            return "none";
        var cores = pieces.Select(p => (Piece: p, Core: p.GetComponentInChildren<CoreComponent>(true))).ToList();
        var standing = cores.Count(c => Standing(c.Core));
        return $"{standing} of {pieces.Length} standing [" + string.Join(", ", cores.Select(c => Describe(c.Piece, c.Core))) + "]";
    }

    private static bool Standing(CoreComponent? core) => core != null && core.gameObject.activeInHierarchy && !core._onDeathInvoked;

    private static string Describe(SiteArtilleryPiece piece, CoreComponent? core)
    {
        var state = Standing(core) ? $"{core!._currentHealth:0}/{core._maxHealth:0}" : "destroyed";
        var brain = piece.GetComponentInChildren<UnitBrain>(true);
        var moved = brain == null ? 0f : Vector2.Distance(brain.transform.position, piece.Spot);
        return $"{state} at ({piece.Spot.x:0}, {piece.Spot.y:0}), moved {moved:0}, {piece.Shots} artillery shot(s)";
    }

    // Spawns a copy of the group under the inactive holder, turned by angle degrees, moves it to the player's side and makes
    // it a fixture before it wakes; returns how it reads in the log.
    private static string Spawn(GameObject prefab, Vector2 spot, float angle, Transform holder)
    {
        var unit = Object.Instantiate(prefab, spot, Quaternion.Euler(0f, 0f, angle), holder);
        unit.name = $"{PieceName} {prefab.name}";
        var flip = UnitFlip.ToPlayerSide(unit);

        foreach (var score in unit.GetComponentsInChildren<EliminationScoringHandler>(true))
            Object.DestroyImmediate(score);
        foreach (var reward in unit.GetComponentsInChildren<MissionRewardHandler>(true))
            Object.DestroyImmediate(reward);
        foreach (var marker in unit.GetComponentsInChildren<TacRadarMarker>(true))
            Object.DestroyImmediate(marker);
        foreach (var hitbox in unit.GetComponentsInChildren<HitHandler>(true))
            hitbox._canTakeCollisionDamage = false;
        foreach (var collision in unit.GetComponentsInChildren<UnitCollisionDamageHandler>(true))
            collision.EnableCollisionDamage = false;

        var artillery = unit.GetComponentsInChildren<UnitWeaponHandler>(true).OrderByDescending(w => w._fireDistance).FirstOrDefault();
        if (artillery != null)
            foreach (var detector in unit.GetComponentsInChildren<UnitDetector>(true).Where(d => (d._detectionLayers & (1 << UnitSides.EnemyLayer)) != 0))
                detector._detectionRadius = Mathf.Max(detector._detectionRadius, artillery._fireDistance);

        var piece = unit.AddComponent<SiteArtilleryPiece>();
        piece.Place(spot);
        CountShots(artillery, piece);
        unit.transform.SetParent(null, true);
        return $"{prefab.name} at ({spot.x:0}, {spot.y:0}), {flip}";
    }

    // Counts the shots of the piece's artillery, its longest-ranged weapon.
    private static void CountShots(UnitWeaponHandler? artillery, SiteArtilleryPiece piece)
    {
        switch (artillery == null ? null : artillery.GetComponent<IWeaponHandler>())
        {
            case ProjectileWeaponHandler projectile: projectile.OnShoot.AddListener(piece.CountShot); break;
            case BeamWeaponHandler beam: beam.OnShoot.AddListener(piece.CountShot); break;
            case WeaponHandler basic: basic.OnShoot.AddListener(piece.CountShot); break;
        }
    }
}
