using System;
using System.Globalization;
using System.Linq;
using Helper;
using ManagerData;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The speed traits of the outfit's units in a mission. A vehicle's top speed is its engine force over its mass
///     times its linear damping (<c>CalculateMaxSpeed</c> of <c>P_WalkerMoveController</c>, <c>P_TankMoveController</c>
///     and <c>P_WheeledMoveController</c>, which derive <c>_maxSpeed</c> from it for steering, limbs and sound), so a
///     speed trait scales the engine force (<c>_engineForce</c>, <c>_acceleration</c>) of the spawned player's unit and of
///     each deployed lancemate. Both are scaled as they spawn, before the controller's <c>Start</c> derives its
///     <c>_maxSpeed</c>. <c>dump-state</c>'s <c>traits</c> shows the player's unit as spawned: its traits, pooled health,
///     engine force, vehicle and mount modifiers and each weapon mount's reload speed.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerLoadoutSpawned))]
[RequiresMember(typeof(P_WalkerMoveController), nameof(P_WalkerMoveController._engineForce))]
[RequiresMember(typeof(P_TankMoveController), nameof(P_TankMoveController._acceleration))]
[RequiresMember(typeof(P_WheeledMoveController), nameof(P_WheeledMoveController._acceleration))]
[RequiresMember(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler._maxHealth))]
[RequiresMember(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler._maxArmor))]
[RequiresMember(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler._maxShield))]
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
        SquadDeployment.LancemateDeployed += OnLancemateDeployed;
        DebugState.Register("traits", Describe);
    }

    private static void OnPlayerSpawned(GameObject vehicle)
    {
        if (!MercMode.State.IsActive)
            return;

        try
        {
            var unit = ActiveOutfit.Company?.SelectedUnit;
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

    private static void OnLancemateDeployed(UnitInstance unit, AiVehicle ally)
    {
        try
        {
            Apply(ally.gameObject, unit);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not apply the speed traits of lancemate {unit}; it moves at its chassis's speed", e);
        }
    }

    // Scales the engine force of the vehicle's move controller by the unit's speed traits.
    private static void Apply(GameObject vehicle, UnitInstance unit)
    {
        var factor = (float)TraitRules.Factor(unit.Changes.Traits, TraitEffectKind.Speed);
        if (factor == 1f)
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
                _logger.Error($"Unit {unit}'s vehicle has no move controller the speed traits know; it moves at its chassis's speed");
                return;
        }

        _logger.Info($"Unit {unit} deployed at {factor:0.###}x engine force: {EngineForce(mover):0.#}");
    }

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

    // "#1 Creaker [reinforced-plating, quick-loaders] | health 410 armor 40 shield 0 | engine force 209 (0.95x) | ...".
    private static string Describe()
    {
        if (_player is not { } player || player.Vehicle == null)
            return "none";

        var unit = player.Unit;
        var health = Object.FindAnyObjectByType<PlayerHealthHandler>();
        var vehicle = player.Loadout.SelectedVehicleItem;
        var mounts = (vehicle == null ? null : vehicle.WeaponMounts) ?? [];
        return $"#{unit.Id} {unit.Name} [{string.Join(", ", unit.Changes.Traits.Select(t => t.Id))}] | " +
               (health == null ? "no health handler" : $"health {health._maxHealth:0.#} armor {health._maxArmor:0.#} shield {health._maxShield:0.#}") + " | " +
               $"engine force {EngineForce(Mover(player.Vehicle))?.ToString("0.#", CultureInfo.InvariantCulture) ?? "?"} " +
               $"({TraitRules.Factor(unit.Changes.Traits, TraitEffectKind.Speed).ToString("0.###", CultureInfo.InvariantCulture)}x) | " +
               $"vehicle modifiers [{string.Join(", ", (vehicle == null ? null : vehicle.VehicleModifiers)?.Select(m => $"{m.ModifierType} {m.ModifierAmount:0.###}") ?? [])}] | " +
               $"mount modifiers [{string.Join(", ", mounts.Select((m, i) => $"{i}:{string.Join("+", (m.Modifiers ?? []).Select(x => $"{x.ModifierType} {x.ModifierAmount:0.###}"))}"))}] | " +
               $"weapon reload speed [{string.Join(", ", mounts.Select((m, i) => $"{i}:{ModifierHelperClass.GetReloadModifier(player.Loadout, m):0.###}x"))}]";
    }
}
