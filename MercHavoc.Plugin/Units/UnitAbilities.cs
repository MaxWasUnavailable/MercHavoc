using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Combat;
using ManagerData;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Items;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     The abilities of the modules fitted to a vehicle (<see cref="ModuleAbilities" />), applied to the spawned player's unit,
///     each deployed squadmate and each enemy variant (<see cref="Apply" />) as they spawn, after their weapons: the shield's
///     regeneration delay on the vehicle's <see cref="HealthHandler" /> (<c>_regenerationShieldDelay</c>, which the game sets
///     on no vehicle) and the reload time and recharge delay of each weapon that recharges over time. They change the
///     spawned instances, never the item data or the weapon templates. <c>dump-state</c>'s <c>abilities</c> shows the
///     abilities and shield delay of the player's unit and of every AI vehicle; <c>weapons</c> shows each weapon's reload time
///     and recharge delay.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerLoadoutSpawned))]
[RequiresMember(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler._healthHandler))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._regenerationShieldDelay))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler.CanRecharge))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._reloadTime))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._rechargeDelay))]
internal static class UnitAbilities
{
    /// <summary>The self-check feature of module abilities.</summary>
    public const string FeatureName = "Module abilities";

    private static ILogger _logger = null!;
    private static PlayerLoadoutData? _loadout;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(UnitAbilities)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; modules' abilities don't apply");
            return;
        }

        P_VehicleSpawner.OnPlayerLoadoutSpawned += loadout => _loadout = loadout;
        P_VehicleSpawner.OnPlayerSpawned += OnPlayerSpawned;
        SquadDeployment.SquadmateDeployed += (unit, ally) => Apply(ally.gameObject, ally.Health, ally.Loadout, $"Squadmate {unit}");
        DebugState.Register("abilities", Describe);
    }

    private static void OnPlayerSpawned(GameObject vehicle)
    {
        var player = Object.FindAnyObjectByType<PlayerHealthHandler>();
        if (OutfitSession.IsActive && _loadout != null && player != null)
            Apply(player.gameObject, player._healthHandler, _loadout, "The player's unit");
    }

    /// <summary>
    ///     Applies the abilities of the modules fitted in <paramref name="loadout" /> to the spawned vehicle: its shield's
    ///     <paramref name="health" /> pool and the weapons below <paramref name="vehicle" />; <paramref name="who" /> names it in
    ///     the log. A vehicle it fails on keeps the game's values, logged. Does nothing while the feature is disabled.
    /// </summary>
    public static void Apply(GameObject vehicle, HealthHandler? health, PlayerLoadoutData loadout, string who)
    {
        if (!Features.IsEnabled(typeof(UnitAbilities)))
            return;
        try
        {
            var abilities = Of(loadout);
            if (abilities.IsNone)
                return;

            if (health != null)
                health._regenerationShieldDelay = (float)abilities.ShieldDelayOf(health._regenerationShieldDelay);
            var recharging = 0;
            foreach (var weapon in vehicle.GetComponentsInChildren<PlayerWeaponHandler>(true).Where(weapon => weapon.CanRecharge))
            {
                var recharge = abilities.Recharging(new WeaponRecharge(true, weapon._reloadTime, weapon._rechargeDelay));
                weapon._reloadTime = (float)recharge.ReloadTime;
                weapon._rechargeDelay = (float)recharge.Delay;
                recharging++;
            }

            _logger.Info($"{who} deployed with module abilities {Describe(abilities)}: shield delay " +
                         $"{(health == null ? "?" : Number(health._regenerationShieldDelay))} s, {recharging} recharging weapon(s)");
        }
        catch (Exception e)
        {
            _logger.Error($"Could not apply the module abilities of {who}; it keeps the game's delays and recharge", e);
        }
    }

    /// <summary>The abilities of the modules fitted in <paramref name="loadout" />, from the item variants among them.</summary>
    public static ModuleAbilities Of(PlayerLoadoutData loadout)
    {
        var variants = ItemVariants.All.Where(variant => variant.AllEffects.Any(effect => ModuleAbilities.Kinds.Contains(effect.Kind)))
            .ToDictionary(variant => variant.Key, StringComparer.OrdinalIgnoreCase);
        return variants.Count == 0
            ? ModuleAbilities.None
            : ModuleAbilities.Of(UnitLoadouts.Read(loadout).Modules.Select(fit => variants.TryGetValue(fit.Item, out var variant) ? variant : null)
                .OfType<ItemVariant>());
    }

    // "player: shield delay 1.05 s (shield delay 0.35x, recharge 1.35x, recharge delay 0.5x); MercHavoc enemy ...: shield delay 3 s (none)".
    private static string Describe()
    {
        var vehicles = new List<string>();
        var player = Object.FindAnyObjectByType<PlayerHealthHandler>();
        if (player != null && AiVehicles.PlayerLoadout is { } loadout)
            vehicles.Add($"player: {Describe(player._healthHandler, loadout)}");
        vehicles.AddRange(AiVehicles.All.Select(vehicle => $"{vehicle.name}: {Describe(vehicle.Health, vehicle.Loadout)}"));
        return vehicles.Count == 0 ? "none" : string.Join("; ", vehicles);
    }

    private static string Describe(HealthHandler? health, PlayerLoadoutData loadout) =>
        $"shield delay {(health == null ? "?" : Number(health._regenerationShieldDelay))} s ({Describe(Of(loadout))})";

    private static string Describe(ModuleAbilities abilities) => abilities.IsNone
        ? "none"
        : $"shield delay {Number(abilities.ShieldDelay)}x, recharge {Number(abilities.Recharge)}x, recharge delay {Number(abilities.RechargeDelay)}x";

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}
