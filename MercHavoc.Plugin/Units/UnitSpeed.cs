using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Helper;
using ManagerData;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The speed traits of the outfit's units and of enemies built from variants in a mission. A vehicle's top speed is
///     its engine force over its mass times its linear damping (<c>CalculateMaxSpeed</c> of <c>P_WalkerMoveController</c>,
///     <c>P_TankMoveController</c> and <c>P_WheeledMoveController</c>, which derive <c>_maxSpeed</c> from it for steering,
///     limbs and sound), so a speed trait scales the engine force (<c>_engineForce</c>, <c>_acceleration</c>) of the
///     spawned player's unit, of each deployed squadmate and of each enemy variant
///     (<see cref="Apply(GameObject, IReadOnlyList{Trait}, string)" />). All are scaled as they spawn, before the
///     controller's <c>Start</c> derives its <c>_maxSpeed</c>. <c>dump-state</c>'s <c>traits</c> shows the player's unit: its traits, pooled health, armour and
///     shield with their regeneration rates, engine force, mass and speed, vehicle and mount modifiers and each weapon
///     mount's reload speed.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerLoadoutSpawned))]
[RequiresMember(typeof(P_WalkerMoveController), nameof(P_WalkerMoveController._engineForce))]
[RequiresMember(typeof(P_TankMoveController), nameof(P_TankMoveController._acceleration))]
[RequiresMember(typeof(P_WheeledMoveController), nameof(P_WheeledMoveController._acceleration))]
[RequiresMember(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler._healthHandler))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentArmor))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentShield))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._regenerationHealthRate))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._regenerationArmorRate))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._regenerationShieldRate))]
internal static class UnitSpeed
{
    /// <summary>The self-check feature of unit speed traits.</summary>
    public const string FeatureName = "Unit speed traits";

    private static ILogger _logger = null!;
    private static PlayerLoadoutData? _loadout;
    private static (UnitInstance Unit, GameObject Vehicle, PlayerLoadoutData Loadout)? _player;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(UnitSpeed)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; units' speed traits don't apply");
            return;
        }

        P_VehicleSpawner.OnPlayerLoadoutSpawned += loadout => _loadout = loadout;
        P_VehicleSpawner.OnPlayerSpawned += OnPlayerSpawned;
        SquadDeployment.SquadmateDeployed += OnSquadmateDeployed;
        DebugState.Register("traits", Describe);
    }

    private static void OnPlayerSpawned(GameObject vehicle)
    {
        try
        {
            var unit = UnitBay.ActiveUnit;
            var loadout = _loadout;
            _player = null;
            if (unit == null || loadout == null || loadout.SelectedVehicleItem == null || loadout.SelectedVehicleItem.UnlockGuid != unit.Chassis)
                return;

            _player = (unit, vehicle, loadout);
            Apply(vehicle, unit);
        }
        catch (Exception e)
        {
            _logger.Error("Could not apply the speed traits of the player's unit; it moves at its chassis's speed", e);
        }
    }

    private static void OnSquadmateDeployed(UnitInstance unit, AiVehicle ally)
    {
        try
        {
            Apply(ally.gameObject, unit);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not apply the speed traits of squadmate {unit}; it moves at its chassis's speed", e);
        }
    }

    private static void Apply(GameObject vehicle, UnitInstance unit) => Apply(vehicle, unit.Changes.Traits, $"Unit {unit}");

    /// <summary>
    ///     Scales the engine force of <paramref name="vehicle" />'s move controller by the speed traits among
    ///     <paramref name="traits" />, as it spawns; <paramref name="who" /> names it in the log. Does nothing while the
    ///     feature is disabled.
    /// </summary>
    public static void Apply(GameObject vehicle, IReadOnlyList<Trait> traits, string who)
    {
        var factor = (float)TraitRules.Factor(traits, TraitEffectKind.Speed);
        if (factor == 1f || !Features.IsEnabled(typeof(UnitSpeed)))
            return;

        var mover = Mover(vehicle);
        switch (mover)
        {
            case P_WalkerMoveController walker:
                walker._engineForce *= factor;
                break;
            case P_TankMoveController tank:
                tank._acceleration *= factor;
                break;
            case P_WheeledMoveController wheeled:
                wheeled._acceleration *= factor;
                break;
            default:
                _logger.Error($"{who}'s vehicle has no move controller the speed traits know; it moves at its chassis's speed");
                return;
        }

        _logger.Info($"{who} deployed at {factor:0.###}x engine force: {EngineForce(mover):0.#}");
    }

    /// <summary>The engine force of <paramref name="vehicle" />'s move controller, or null without one the speed traits know.</summary>
    public static float? EngineForce(GameObject vehicle) => EngineForce(Mover(vehicle));

    /// <summary>
    ///     The drive of <paramref name="prefab" />, a chassis's vehicle prefab, as the vehicle builder reads it: its move
    ///     controller's engine force and its body's linear damping; null without a move controller the speed traits know.
    /// </summary>
    public static Drive? ChassisDrive(GameObject prefab)
    {
        var walker = prefab.GetComponentInChildren<P_WalkerMoveController>(true);
        var tank = prefab.GetComponentInChildren<P_TankMoveController>(true);
        var wheeled = prefab.GetComponentInChildren<P_WheeledMoveController>(true);
        float? force = walker != null ? walker.EngineForce : tank != null ? tank.Acceleration : wheeled != null ? wheeled.Acceleration : null;
        if (force == null)
            return null;

        var mover = prefab.GetComponentInChildren<P_MoveController>(true);
        var body = mover != null && mover.Rb != null ? mover.Rb : prefab.GetComponentInChildren<Rigidbody2D>(true);
        return new Drive(force.Value, body == null ? 0f : body.linearDamping);
    }

    /// <summary><paramref name="drive" /> with the speed traits among <paramref name="traits" />, as a vehicle with them spawns; the drive itself while the feature is disabled.</summary>
    public static Drive Of(IReadOnlyList<Trait> traits, Drive drive) => Features.IsEnabled(typeof(UnitSpeed)) ? drive.With(traits) : drive;

    private static P_MoveController? Mover(GameObject vehicle)
    {
        var mover = vehicle.GetComponentInChildren<P_MoveController>();
        if (mover == null)
            mover = vehicle.GetComponentInParent<P_MoveController>();
        return mover == null ? null : mover;
    }

    private static float? EngineForce(P_MoveController? mover) => mover switch
    {
        P_WalkerMoveController walker => walker._engineForce,
        P_TankMoveController tank => tank._acceleration,
        P_WheeledMoveController wheeled => wheeled._acceleration,
        _ => null
    };

    // "#1 Creaker [reinforced-plating, quick-loaders] | health 380/410 armor 40/40 shield 0/0 | regeneration 3/0/0 | engine force 209 (0.95x) | mass 18.5 speed 4.2 | ...".
    private static string Describe()
    {
        if (_player is not { } player || player.Vehicle == null)
            return "none";

        var unit = player.Unit;
        var health = Object.FindAnyObjectByType<PlayerHealthHandler>();
        var body = PlayerUnit.Body();
        var vehicle = player.Loadout.SelectedVehicleItem;
        var mounts = (vehicle == null ? null : vehicle.WeaponMounts) ?? [];
        return $"#{unit.Id} {unit.Name} [{string.Join(", ", unit.Changes.Traits.Select(t => t.Id))}] | " +
               Pools(health) + " | " +
               $"engine force {EngineForce(Mover(player.Vehicle))?.ToString("0.#", CultureInfo.InvariantCulture) ?? "?"} " +
               $"({TraitRules.Factor(unit.Changes.Traits, TraitEffectKind.Speed).ToString("0.###", CultureInfo.InvariantCulture)}x) | " +
               (body == null ? "no body" : $"mass {body.mass:0.##} speed {body.linearVelocity.magnitude:0.##}") + " | " +
               $"vehicle modifiers [{string.Join(", ", (vehicle == null ? null : vehicle.VehicleModifiers)?.Select(m => $"{m.ModifierType} {m.ModifierAmount:0.###}") ?? [])}] | " +
               $"mount modifiers [{string.Join(", ", mounts.Select((m, i) => $"{i}:{string.Join("+", (m.Modifiers ?? []).Select(x => $"{x.ModifierType} {x.ModifierAmount:0.###}"))}"))}] | " +
               $"weapon reload speed [{string.Join(", ", mounts.Select((m, i) => $"{i}:{ModifierHelperClass.GetReloadModifier(player.Loadout, m):0.###}x"))}]";
    }

    private static string Pools(PlayerHealthHandler? player)
    {
        if (player == null || player._healthHandler == null)
            return "no health handler";
        var pool = player._healthHandler;
        return $"health {pool._currentHealth:0.#}/{pool._maxHealth:0.#} armor {pool._currentArmor:0.#}/{pool._maxArmor:0.#} " +
               $"shield {pool._currentShield:0.#}/{pool._maxShield:0.#} | " +
               $"regeneration {pool._regenerationHealthRate:0.##}/{pool._regenerationArmorRate:0.##}/{pool._regenerationShieldRate:0.##}";
    }
}
