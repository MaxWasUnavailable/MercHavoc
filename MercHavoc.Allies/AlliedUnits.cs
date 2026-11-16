using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ManagerData;
using MercHavoc.Allies.Isolation;
using MercHavoc.Allies.Patches;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies;

/// <summary>
///     Spawns player vehicle prefabs under AI control on the player's side (<see cref="AlliedUnit" />) and keeps them
///     apart from the one player-controlled vehicle. A spawned unit keeps its prefab's movement, weapons, ammo and pooled
///     health, loads its own loadout, and loses the bridges to the player's HUD, death flow, camera shake and direction
///     marker. The player-scoped static events (<see cref="PlayerEvents" />) never take a handler from an allied unit,
///     also when its components are disabled and enabled again, and the mission triggers (<c>CollisionTrigger</c>) ignore
///     its colliders.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_WeaponSpawner), nameof(P_WeaponSpawner.LoadWeapon))]
[RequiresMember(typeof(P_ModuleMountSpawner), nameof(P_ModuleMountSpawner.LoadModule))]
[RequiresMember(typeof(P_SupportSpawner), nameof(P_SupportSpawner.LoadSupport))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerLoadoutSpawned))]
[RequiresMember(typeof(SettingObjectEnabler), nameof(SettingObjectEnabler._prefKey))]
[RequiresMember(typeof(SettingObjectEnabler), nameof(SettingObjectEnabler._object))]
public static class AlliedUnits
{
    /// <summary>The self-check feature of allied units.</summary>
    public const string FeatureName = "Allies";

    // Terrain, player side and enemy side: what a spawn spot must be clear of.
    private const int BlockingMask = (1 << 0) | (1 << 6) | (1 << 9);

    private static readonly List<AlliedUnit> Live = [];
    private static readonly HashSet<Transform> OwnedRoots = [];
    private static ILogger _logger = null!;
    private static bool _guarded;
    private static int _nextIndex = 1;

    /// <summary>True if allied units can be spawned: the feature passed the self-check and the event guards are applied.</summary>
    public static bool IsAvailable => _guarded && Features.IsEnabled(typeof(AlliedUnits));

    /// <summary>The allied units in the scene, in spawn order.</summary>
    public static IReadOnlyList<AlliedUnit> All
    {
        get
        {
            Live.RemoveAll(unit => unit == null);
            return Live;
        }
    }

    /// <summary>The vehicle the player spawned in the current scene, or null.</summary>
    public static GameObject? PlayerVehicle { get; private set; }

    /// <summary>The loadout the player's vehicle spawned with, or null.</summary>
    public static PlayerLoadoutData? PlayerLoadout { get; private set; }

    internal static ILogger Logger => _logger;

    /// <summary>
    ///     Raised once a unit is set up: loadout loaded, health sized, isolated. The place to attach per-unit systems
    ///     such as section damage.
    /// </summary>
    public static event Action<AlliedUnit>? Spawned;

    /// <summary>Raised when an allied unit takes damage.</summary>
    public static event Action<AlliedUnit>? Damaged;

    /// <summary>Raised when an allied unit is destroyed; its wreck stays in the scene.</summary>
    public static event Action<AlliedUnit>? Destroyed;

    internal static void Initialize(ILogger logger, Harmony harmony)
    {
        _logger = logger;
        _guarded = PlayerEventGuard.IsApplied(harmony);
        if (!IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; no allied units can be spawned");
            return;
        }

        P_VehicleSpawner.OnPlayerLoadoutSpawned += loadout => PlayerLoadout = loadout;
        P_VehicleSpawner.OnPlayerSpawned += vehicle => PlayerVehicle = vehicle;
        DebugState.Register("allies", () => All.Count == 0 ? "none" : string.Join("; ", All.Select(unit => $"[{unit.Index}] {unit.name} {unit.State}")));
        DebugState.Register("ally-subscriptions-blocked", () => PlayerEventGuard.Blocked);
        DebugState.Register("ally-triggers-ignored", () => CollisionTriggerPatch.Ignored);
        DebugState.Register("ally-collisions-ignored", () => UnitCollisionDamagePatch.Ignored);
    }

    /// <summary>
    ///     Spawns <paramref name="loadout" />'s vehicle at <paramref name="position" /> under AI control, following
    ///     <paramref name="leader" />. The unit takes ownership of <paramref name="loadout" />, which must be its own
    ///     runtime instance (never the game's active loadout), and destroys it with itself.
    /// </summary>
    /// <exception cref="InvalidOperationException">Allied units are unavailable.</exception>
    public static AlliedUnit Spawn(PlayerLoadoutData loadout, Vector2 position, Transform? leader, string name, IAllyBehaviour? behaviour = null)
    {
        if (!IsAvailable)
            throw new InvalidOperationException($"Feature '{FeatureName}' is disabled");

        // The prefab is instantiated under an inactive holder, so the player bridges can go before any Awake runs.
        var holder = new GameObject("MercHavoc ally holder");
        holder.SetActive(false);
        OwnedRoots.Add(holder.transform);
        GameObject? vehicle = null;
        try
        {
            vehicle = Object.Instantiate(loadout.SelectedVehicleItem.ItemPrefab, position, Quaternion.identity, holder.transform);
            vehicle.SetActive(true);
            vehicle.name = name;
            var stripped = Strip(vehicle);
            // RVOHandler moves its avoidance object to the scene root in Start; it stays owned there.
            var detached = vehicle.GetComponentsInChildren<RVOHandler>(true).Select(handler => handler.transform).ToList();
            var unit = vehicle.AddComponent<AlliedUnit>();
            unit.enabled = false;
            OwnedRoots.Add(vehicle.transform);
            OwnedRoots.UnionWith(detached);

            vehicle.transform.SetParent(null, true);
            unit.Setup(_nextIndex++, loadout, leader, behaviour ?? StandardBehaviour.Instance, detached);
            var swept = PlayerEvents.Detach(vehicle.transform);
            Live.Add(unit);
            _logger.Info($"Spawned allied unit {unit.Describe()}; removed {string.Join(", ", stripped.DefaultIfEmpty("nothing"))}" +
                         (swept.Count == 0 ? "" : $"; swept {swept.Count} player-scoped handler(s) the guards missed: {string.Join("; ", swept)}"));
            Raise(Spawned, unit, nameof(Spawned));
            return unit;
        }
        catch
        {
            if (vehicle != null)
                Object.DestroyImmediate(vehicle);
            throw;
        }
        finally
        {
            OwnedRoots.Remove(holder.transform);
            Object.Destroy(holder);
        }
    }

    /// <summary>True if <paramref name="component" /> belongs to an allied unit, its detached avoidance object included.</summary>
    public static bool Owns(Component? component) =>
        OwnedRoots.Count > 0 && component != null && OwnedRoots.Contains(component.transform.root);

    /// <summary>True if <paramref name="component" /> belongs to an allied unit or to the player's vehicle.</summary>
    public static bool IsPlayerSide(Component? component) =>
        Owns(component) || (component != null && PlayerVehicle != null && component.transform.IsChildOf(PlayerVehicle.transform));

    /// <summary>A spot near <paramref name="center" /> clear of terrain and units.</summary>
    public static Vector2 FreeSpotNear(Vector2 center)
    {
        for (var ring = 1; ring <= 4; ring++)
        for (var step = 0; step < 8; step++)
        {
            var angle = step * Mathf.PI / 4f + ring * 0.4f;
            var spot = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (8f * ring);
            if (Physics2D.OverlapCircle(spot, 4f, BlockingMask) == null)
                return spot;
        }

        return center + Vector2.right * 10f;
    }

    internal static void OnDamaged(AlliedUnit unit) => Raise(Damaged, unit, nameof(Damaged));

    internal static void OnDestroyed(AlliedUnit unit) => Raise(Destroyed, unit, nameof(Destroyed));

    internal static void Release(Transform root, IEnumerable<Transform> detached)
    {
        OwnedRoots.Remove(root);
        foreach (var transform in detached)
        {
            OwnedRoots.Remove(transform);
            if (transform != null)
                Object.Destroy(transform.gameObject);
        }
    }

    // Removes what ties the prefab to the player before any of its components wakes up: the pooled-health bridge to the
    // player's HUD and death flow, the camera shake, and the objects shown by player settings (the direction marker).
    private static List<string> Strip(GameObject vehicle)
    {
        var removed = new List<string>();
        foreach (var bridge in vehicle.GetComponentsInChildren<PlayerHealthHandler>(true))
        {
            Object.DestroyImmediate(bridge);
            removed.Add(nameof(PlayerHealthHandler));
        }

        foreach (var impulse in vehicle.GetComponentsInChildren<CameraImpulseHandler>(true))
        {
            Object.DestroyImmediate(impulse);
            removed.Add(nameof(CameraImpulseHandler));
        }

        foreach (var enabler in vehicle.GetComponentsInChildren<SettingObjectEnabler>(true))
        {
            if (enabler._object != null)
            {
                enabler._object.SetActive(false);
                removed.Add($"{enabler._prefKey} object '{enabler._object.name}'");
            }

            Object.DestroyImmediate(enabler);
        }

        return removed;
    }

    private static void Raise(Action<AlliedUnit>? handlers, AlliedUnit unit, string name)
    {
        if (handlers == null)
            return;
        foreach (var handler in handlers.GetInvocationList().Cast<Action<AlliedUnit>>())
        {
            try
            {
                handler(unit);
            }
            catch (Exception e)
            {
                _logger.Error($"A {name} handler failed for allied unit {unit.name}", e);
            }
        }
    }
}
