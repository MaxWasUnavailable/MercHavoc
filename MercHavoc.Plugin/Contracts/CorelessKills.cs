using System;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Plugin.Debriefs;
using Units.ComponentSystem;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Counts the destruction of a mission scene's HIVE units without a <see cref="CoreComponent" />, which
///     <see cref="Patches.CoreComponentPatch" /> can't see: units of the game's older kind, whose root carries a
///     <see cref="Unit" /> and the <see cref="HealthHandler" /> they die by. Those the debrief rules name
///     (<see cref="DebriefRules.KillOf" />) are a kill of the running contract, with a kill feed line.
/// </summary>
[Feature(ContractRun.SalvageFeatureName)]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler.OnDeath))]
internal static class CorelessKills
{
    private static ILogger _logger = null!;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (Features.IsEnabled(typeof(CorelessKills)))
            ContractRun.MissionStarted += OnMissionStarted;
    }

    private static void OnMissionStarted(Contract contract)
    {
        if (OutfitDebrief.Rules is not { } rules)
            return;

        try
        {
            foreach (var unit in Object.FindObjectsByType<Unit>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (unit.gameObject.layer == EnemyUnits.EnemyLayer && unit.TryGetComponent<HealthHandler>(out var health) &&
                    unit.GetComponentInChildren<CoreComponent>(true) == null && rules.KillOf(unit.name) is { } kill)
                    health.OnDeath.AddListener(() => OnDeath(kill));
        }
        catch (Exception e)
        {
            _logger.Error($"Contract '{contract.Name}': could not find its units without a core; their destruction isn't counted", e);
        }
    }

    private static void OnDeath(CoreKill kill)
    {
        try
        {
            ContractRun.RecordKill(kill);
            if (Features.IsEnabled(typeof(KillFeed)))
                KillFeed.Show(kill.Name);
        }
        catch (Exception e)
        {
            _logger.Error($"Failed to count the destroyed {kill.Name}", e);
        }
    }
}
