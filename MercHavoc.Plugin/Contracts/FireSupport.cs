using System;
using System.Linq;
using Combat;
using DataManager;
using ManagerData;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.UI;
using Support;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The strikes the outfit's base gives a contract's mission (<see cref="FireMissions" />): their items
///     (<see cref="StrikeItems" />) are in the support slots of the loadout the player's unit spawns with while the contract
///     runs, so the game spawns them, shows their HUD rows and calls them on its ability keys. The loadout manager's
///     selections, which the game saves, never hold them. Each is called once: its handler is switched off as it is used,
///     while its shells fall on, and its HUD row goes once they have (<see cref="SpentSupportRow" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager._playerLoadoutData))]
[RequiresMember(typeof(PlayerSupportHandler), nameof(PlayerSupportHandler.OnSupportUsed))]
[RequiresMember(typeof(PlayerSupportHandler), nameof(PlayerSupportHandler._supportId))]
[RequiresMember(typeof(PlayerSupportHandler), nameof(PlayerSupportHandler.CheckSupport))]
[RequiresMember(typeof(PlayerStrikeHandler), nameof(PlayerStrikeHandler._strikeAmount))]
[RequiresMember(typeof(PlayerStrikeHandler), nameof(PlayerStrikeHandler._radius))]
[RequiresMember(typeof(PlayerStrikeHandler), nameof(PlayerStrikeHandler._randomExtraDelay))]
[RequiresMember(typeof(PlayerStrikeHandler), nameof(PlayerStrikeHandler._pointer))]
[RequiresMember(typeof(PlayerStrikeHandler), nameof(PlayerStrikeHandler._strikePrefabs))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._shellObject))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._delay))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._randomExtraDelay))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._strikeAmount))]
[RequiresMember(typeof(ProjectileWeaponHandler), nameof(ProjectileWeaponHandler._bulletPrefab))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionDamage))]
[RequiresMember(typeof(ExplosionHandler), nameof(ExplosionHandler._explosionRadius))]
internal static class FireSupport
{
    /// <summary>The self-check feature of the base's strikes.</summary>
    public const string FeatureName = "Fire support";

    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(FireSupport)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; the base's strikes can't be called");
            return;
        }

        PlayerSupportHandler.OnSupportUsed += OnUsed;
        DebugState.Register("fire-support", Describe);
    }

    /// <summary>Puts the strikes of the active outfit's base for <paramref name="contract" /> in the support slots; one that can't be made is left out.</summary>
    public static void Ready(Contract contract)
    {
        if (!Features.IsEnabled(typeof(FireSupport)) || ActiveOutfit.Company is not { } company)
            return;
        var missions = FireMissions.For(company.Base, contract);
        if (missions.Count == 0 || Loadout() is not { } loadout)
            return;

        for (var slot = 0; slot < missions.Count; slot++)
            try
            {
                loadout.SelectedSupportItems[slot] = StrikeItems.Of(missions[slot]);
            }
            catch (Exception e)
            {
                _logger.Error($"Could not ready the strike '{missions[slot].Name}'; the contract is played without it", e);
            }

        _logger.Info($"Fire support for '{contract.Name}': {Describe()}");
    }

    /// <summary>Empties the support slots.</summary>
    public static void StandDown()
    {
        if (Features.IsEnabled(typeof(FireSupport)) && Loadout() is { } loadout)
            Array.Clear(loadout.SelectedSupportItems, 0, loadout.SelectedSupportItems.Length);
    }

    /// <summary>Calls the first strike not used yet on <paramref name="spot" />, as its key does; false when there is none.</summary>
    public static bool Call(Vector2 spot)
    {
        var handler = Handlers().Where(h => h.isActiveAndEnabled).OrderBy(h => h._supportId).FirstOrDefault();
        if (handler == null)
            return false;
        handler.GetComponent<PlayerStrikeHandler>()._pointer.position = spot;
        handler.CheckSupport(handler._supportId);
        return !handler.enabled;
    }

    private static void OnUsed(int slot, float activeSeconds, float rearmSeconds)
    {
        if (!ContractRun.Active)
            return;
        var used = Handlers().Where(h => h._supportId == slot).ToList();
        foreach (var handler in used)
            handler.enabled = false;
        SpentSupportRow.Follow(slot, activeSeconds + used.Select(FallSeconds).DefaultIfEmpty().Max());
        _logger.Info($"Fire support {slot + 1} called");
    }

    // The longest a shell of the strike takes to land once it is fired; the strike's active time ends as the last is fired.
    private static float FallSeconds(PlayerSupportHandler handler) =>
        handler.GetComponent<PlayerStrikeHandler>()._strikePrefabs.SelectMany(prefab => prefab.GetComponents<StrikeHandler>())
            .Select(shell => shell._delay + (shell._strikeAmount > 1 ? shell._randomExtraDelay : 0f)).DefaultIfEmpty().Max();

    private static PlayerSupportHandler[] Handlers() => Object.FindObjectsByType<PlayerSupportHandler>(FindObjectsSortMode.None);

    private static PlayerLoadoutData? Loadout()
    {
        var manager = Object.FindAnyObjectByType<PlayerLoadoutManager>();
        return manager == null || manager._playerLoadoutData == null ? null : manager._playerLoadoutData;
    }

    // "slots [Mortars, -, -, -]; in the mission: 1 ready", the strikes of the loaded scene.
    private static string Describe()
    {
        var items = Loadout()?.SelectedSupportItems.Select(item => item == null ? "-" : item.ItemName) ?? ["none"];
        var handlers = Handlers();
        return $"slots [{string.Join(", ", items)}]; in the mission: " +
               (handlers.Length == 0 ? "none" : string.Join(", ", handlers.OrderBy(h => h._supportId).Select(h => $"{h._supportId + 1} {(h.enabled ? "ready" : "used")}")));
    }
}
