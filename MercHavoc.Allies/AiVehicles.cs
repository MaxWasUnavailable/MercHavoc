using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ManagerData;
using MercHavoc.Allies.Isolation;
using MercHavoc.Allies.Patches;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies;

/// <summary>
///     Spawns player vehicle prefabs under AI control (<see cref="AiVehicle" />) on either side and keeps them apart from
///     the one player-controlled vehicle. A spawned vehicle keeps its prefab's movement, weapons, ammo and pooled health,
///     loads its own loadout, and loses the bridges to the player's HUD, death flow, camera shake and direction marker.
///     An enemy-side vehicle is then moved to the enemy side with its projectiles (<see cref="Sides.SideFlip" />). The
///     player-scoped static events (<see cref="PlayerEvents" />) never take a handler from an AI vehicle, also when its
///     components are disabled and enabled again, the mission triggers (<c>CollisionTrigger</c>) ignore its colliders,
///     and collisions between vehicles of one side do no damage. A vehicle can go unnoticed by its opponents
///     (<see cref="AiVehicle.Unnoticed" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_WeaponSpawner), nameof(P_WeaponSpawner.LoadWeapon))]
[RequiresMember(typeof(P_ModuleMountSpawner), nameof(P_ModuleMountSpawner.LoadModule))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerLoadoutSpawned))]
[RequiresMember(typeof(SettingObjectEnabler), nameof(SettingObjectEnabler._prefKey))]
[RequiresMember(typeof(SettingObjectEnabler), nameof(SettingObjectEnabler._object))]
public static class AiVehicles
{
    /// <summary>The self-check feature of AI vehicles.</summary>
    public const string FeatureName = "AI vehicles";

    // Terrain and both sides' units: what a spawn spot must be clear of.
    private const int BlockingMask = MapLayers.Impassable | (1 << UnitSides.PlayerLayer) | (1 << UnitSides.EnemyLayer);

    private static readonly List<AiVehicle> Live = [];

    // The roots of every AI vehicle's objects, its detached avoidance objects included, with the vehicle's side.
    private static readonly Dictionary<Transform, UnitSide> OwnedRoots = new();

    // The roots of the vehicles no opponent notices (AiVehicle.Unnoticed), their detached avoidance objects included.
    private static readonly HashSet<Transform> UnnoticedRoots = [];
    private static ILogger _logger = null!;
    private static bool _guarded;
    private static int _nextIndex = 1;

    /// <summary>True if AI vehicles can be spawned: the feature passed the self-check and the event guards are applied.</summary>
    public static bool IsAvailable => _guarded && Features.IsEnabled(typeof(AiVehicles));

    /// <summary>The AI vehicles of both sides in the scene, in spawn order.</summary>
    public static IReadOnlyList<AiVehicle> All
    {
        get
        {
            Live.RemoveAll(vehicle => vehicle == null);
            return Live;
        }
    }

    /// <summary>The vehicle the player spawned in the current scene, or null.</summary>
    public static GameObject? PlayerVehicle { get; private set; }

    /// <summary>The loadout the player's vehicle spawned with, or null.</summary>
    public static PlayerLoadoutData? PlayerLoadout { get; private set; }

    internal static ILogger Logger => _logger;

    /// <summary>
    ///     Raised once a vehicle is set up: loadout loaded, health sized, moved to its side, isolated. The place to attach
    ///     per-vehicle systems such as section damage.
    /// </summary>
    public static event Action<AiVehicle>? Spawned;

    /// <summary>Raised when an AI vehicle takes damage.</summary>
    public static event Action<AiVehicle>? Damaged;

    /// <summary>Raised when an AI vehicle is destroyed; its wreck stays in the scene.</summary>
    public static event Action<AiVehicle>? Destroyed;

    internal static void Initialize(ILogger logger, Harmony harmony)
    {
        _logger = logger;
        _guarded = PlayerEventGuard.IsApplied(harmony);
        if (!IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; no AI vehicles can be spawned");
            return;
        }

        P_VehicleSpawner.OnPlayerLoadoutSpawned += loadout => PlayerLoadout = loadout;
        P_VehicleSpawner.OnPlayerSpawned += vehicle => PlayerVehicle = vehicle;
        PlayerFire.Initialize();
        DebugState.Register("ai-vehicles", () => All.Count == 0 ? "none" : string.Join("; ", All.Select(v => $"[{v.Index}] {v.name} {v.Side} {v.State}")));
        DebugState.Register("ai-subscriptions-blocked", () => PlayerEventGuard.Blocked);
        DebugState.Register("ai-triggers-ignored", () => CollisionTriggerPatch.Ignored);
        DebugState.Register("ai-collisions-ignored", () => FriendlyCollisionPatch.Ignored);
        DebugState.Register("ai-unnoticed", () => $"{All.Count(v => v.Unnoticed)} vehicle(s), passed over {UnitDetectorPatch.Passed + AiDetectorPatch.Passed} time(s)");
    }

    /// <summary>The places <paramref name="vehicles" /> would take on <paramref name="order" />, a position to take, in their order.</summary>
    public static IReadOnlyList<Vector2> PlacesOn(UnitOrder order, IReadOnlyList<AiVehicle> vehicles) => HeldPosition.Preview(order, vehicles);

    /// <summary>The AI vehicles on <paramref name="side" />, in spawn order.</summary>
    public static IEnumerable<AiVehicle> OnSide(UnitSide side) => All.Where(vehicle => vehicle.Side == side);

    /// <summary>
    ///     The hitboxes of the opponents that the player's vehicle and those that follow it know of
    ///     (<see cref="SquadKnowledge" />), as they last saw them.
    /// </summary>
    public static IEnumerable<Sighting<Collider2D>> KnownOpponents() =>
        PlayerVehicle == null ? [] : SquadKnowledge.Of(PlayerVehicle.transform).Opponents.Sightings();

    /// <summary>Has the player's vehicle look for opponents if it is time to, as a squad does on its own; call every frame.</summary>
    public static void Look()
    {
        if (PlayerVehicle != null)
            SquadKnowledge.Of(PlayerVehicle.transform).Look();
    }

    /// <summary>
    ///     Spawns <paramref name="loadout" />'s vehicle at <paramref name="position" /> under AI control on
    ///     <paramref name="side" />, following <paramref name="leader" /> if one is given. The vehicle takes ownership of
    ///     <paramref name="loadout" />, which must be its own runtime instance (never the game's active loadout), and
    ///     destroys it with itself.
    /// </summary>
    /// <exception cref="InvalidOperationException">AI vehicles are unavailable.</exception>
    public static AiVehicle Spawn(PlayerLoadoutData loadout, Vector2 position, UnitSide side, Transform? leader, string name,
        IAiBehaviour? behaviour = null)
    {
        if (!IsAvailable)
            throw new InvalidOperationException($"Feature '{FeatureName}' is disabled");

        // The prefab is instantiated under an inactive holder, so the player bridges can go before any Awake runs.
        var holder = new GameObject("MercHavoc AI vehicle holder");
        holder.SetActive(false);
        OwnedRoots[holder.transform] = side;
        GameObject? vehicle = null;
        try
        {
            vehicle = Object.Instantiate(loadout.SelectedVehicleItem.ItemPrefab, position, Quaternion.identity, holder.transform);
            vehicle.SetActive(true);
            vehicle.name = name;
            var stripped = Strip(vehicle);
            // RVOHandler moves its avoidance object to the scene root in Start; it stays owned there.
            var detached = vehicle.GetComponentsInChildren<RVOHandler>(true).Select(handler => handler.transform).ToList();
            var unit = vehicle.AddComponent<AiVehicle>();
            unit.enabled = false;
            OwnedRoots[vehicle.transform] = side;
            foreach (var transform in detached)
                OwnedRoots[transform] = side;

            vehicle.transform.SetParent(null, true);
            unit.Setup(_nextIndex++, loadout, side, leader, behaviour ?? StandardBehaviour.Instance, detached);
            var swept = PlayerEvents.Detach(vehicle.transform);
            Live.Add(unit);
            _logger.Info($"Spawned AI vehicle {unit.Describe()}; removed {string.Join(", ", stripped.DefaultIfEmpty("nothing"))}" +
                         (unit.Flip == null ? "" : $"; flipped {unit.Flip}") +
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

    /// <summary>True if <paramref name="component" /> belongs to an AI vehicle, its detached avoidance object included.</summary>
    public static bool Owns(Component? component) =>
        OwnedRoots.Count > 0 && component != null && OwnedRoots.ContainsKey(component.transform.root);

    /// <summary>
    ///     The side of <paramref name="component" />: its AI vehicle's, the player's for the player's vehicle, otherwise the
    ///     side of its object's unit layer; null for an object on no unit layer.
    /// </summary>
    public static UnitSide? SideOf(Component? component)
    {
        if (component == null)
            return null;
        if (OwnedRoots.TryGetValue(component.transform.root, out var side))
            return side;
        if (PlayerVehicle != null && component.transform.IsChildOf(PlayerVehicle.transform))
            return UnitSide.Player;
        return UnitSides.OfLayer(component.gameObject.layer);
    }

    /// <summary>
    ///     A spot near <paramref name="center" /> clear of terrain and units and, when given, accepted by
    ///     <paramref name="placeable" /> (on the map, walkable); when no clear spot is accepted, the first clear one.
    /// </summary>
    public static Vector2 FreeSpotNear(Vector2 center, Func<Vector2, bool>? placeable = null)
    {
        var spot = FreeSpots.Near(new System.Numerics.Vector2(center.x, center.y),
            s => Physics2D.OverlapCircle(new Vector2(s.X, s.Y), 4f, BlockingMask) == null,
            s => placeable == null || placeable(new Vector2(s.X, s.Y)));
        return new Vector2(spot.X, spot.Y);
    }

    internal static void OnDamaged(AiVehicle vehicle) => Raise(Damaged, vehicle, nameof(Damaged));

    internal static void OnDestroyed(AiVehicle vehicle) => Raise(Destroyed, vehicle, nameof(Destroyed));

    /// <summary>True if <paramref name="target" /> belongs to an AI vehicle no opponent notices (<see cref="AiVehicle.Unnoticed" />).</summary>
    public static bool IsUnnoticed(GameObject? target) =>
        UnnoticedRoots.Count > 0 && target != null && UnnoticedRoots.Contains(target.transform.root);

    /// <summary>True while an AI vehicle goes unnoticed.</summary>
    internal static bool AnyUnnoticed => UnnoticedRoots.Count > 0;

    internal static void SetUnnoticed(Transform root, IEnumerable<Transform> detached, bool unnoticed)
    {
        foreach (var transform in detached.Prepend(root))
            if (unnoticed)
                UnnoticedRoots.Add(transform);
            else
                UnnoticedRoots.Remove(transform);
    }

    internal static void Release(Transform root, IEnumerable<Transform> detached)
    {
        OwnedRoots.Remove(root);
        UnnoticedRoots.Remove(root);
        foreach (var transform in detached)
        {
            OwnedRoots.Remove(transform);
            UnnoticedRoots.Remove(transform);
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

    private static void Raise(Action<AiVehicle>? handlers, AiVehicle vehicle, string name)
    {
        if (handlers == null)
            return;
        foreach (var handler in handlers.GetInvocationList().Cast<Action<AiVehicle>>())
        {
            try
            {
                handler(vehicle);
            }
            catch (Exception e)
            {
                _logger.Error($"A {name} handler failed for AI vehicle {vehicle.name}", e);
            }
        }
    }
}
