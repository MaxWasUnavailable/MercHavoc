using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Patches;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     Brings the squad into a contract's mission by drop pod. The game spawns the main unit and the lancemates where it
///     always does; each is hidden there (<see cref="PodCargo" />) while one of the game's support pod strikes comes
///     down on its spot (<see cref="PodDrop" />), and is out once its pod has opened, in the order and at the times of
///     the <see cref="DropPlan" />. Until then the player's move, fire and support input is held
///     (<see cref="PlayerInputControllerDropPatch" />) and a lancemate's driver is off. In merc mode only, while a
///     contract runs.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner._objectsToChildToPlayer))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._strikePrefabs))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._delay))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._indicatorMaxSize))]
[RequiresMember(typeof(StrikeHandler), nameof(StrikeHandler._indicatorMinSize))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._content))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._openDelay))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler._collisionLayers))]
[RequiresMember(typeof(DropPodHandler), nameof(DropPodHandler.OnOpen))]
internal static class SquadDrop
{
    /// <summary>The self-check feature of the entry by drop pod.</summary>
    public const string FeatureName = "Drop entry";

    // The game's loading scene, shown between leaving one scene and loading the next.
    private const string LoadingScene = "LoadingScene";

    private static ILogger _logger = null!;
    private static int _lancemates;
    private static readonly List<string> Drops = [];

    /// <summary>True while the main unit is in its pod: the player's move, fire and support input is held.</summary>
    public static bool HoldsInput { get; private set; }

    internal static void Initialize(ILogger logger, Harmony harmony)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(SquadDrop)) || !PlayerInputControllerDropPatch.IsApplied(harmony))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; units appear at their spawn points");
            return;
        }

        P_VehicleSpawner.OnPlayerSpawned += OnPlayerSpawned;
        SquadDeployment.LancemateDeployed += OnLancemateDeployed;
        SceneManager.sceneLoaded += OnSceneLoaded;
        DebugState.Register("drop", () => $"input held {HoldsInput}; drops [{string.Join("; ", Drops)}]");
    }

    private static bool DropsNow => MercMode.State.IsActive && ContractRun.Active;

    private static void OnPlayerSpawned(GameObject vehicle)
    {
        if (!DropsNow)
            return;
        try
        {
            var spawner = vehicle.GetComponentInParent<P_VehicleSpawner>();
            var carried = spawner == null || spawner._objectsToChildToPlayer == null
                ? []
                : spawner._objectsToChildToPlayer.Where(o => o != null).Select(o => o.transform).ToList();
            HoldsInput = true;
            Drop(UnitRoot(vehicle.transform, spawner), 0, carried, "main unit", () => HoldsInput = false);
        }
        catch (Exception e)
        {
            HoldsInput = false;
            _logger.Error("Could not drop the main unit by pod", e);
        }
    }

    private static void OnLancemateDeployed(UnitInstance unit, AlliedUnit ally)
    {
        if (!DropsNow)
            return;
        try
        {
            ally.enabled = false;
            Drop(ally.gameObject, ++_lancemates, [], $"lancemate {unit}", () => ally.enabled = true);
        }
        catch (Exception e)
        {
            ally.enabled = true;
            _logger.Error($"Could not drop lancemate {unit} by pod", e);
        }
    }

    // Hides the unit and starts its pod; without a pod the unit is out at once.
    private static void Drop(GameObject unit, int place, IReadOnlyCollection<Transform> carried, string who, Action onOut)
    {
        var pods = PodStrike.Find();
        if (pods == null)
        {
            _logger.Warn($"No support pod strike is loaded; the {who} appears at its spawn point");
            onOut();
            return;
        }

        var plan = new DropPlan(pods.Strike._delay, pods.Pod._openDelay);
        var cargo = new PodCargo(unit, carried);
        try
        {
            PodDrop.Begin(unit, cargo, pods, plan.CallAt(place), plan.InPodSeconds, () =>
            {
                onOut();
                Drops.Add($"{who} out at {Time.timeSinceLevelLoad:0.0}s");
                _logger.Info($"The {who} is out of its drop pod");
            }, _logger);
        }
        catch
        {
            cargo.Reveal();
            throw;
        }

        Drops.Add($"{who} in pod '{pods.Pod.name}', size {cargo.Size:0.#}");
        _logger.Info($"The {who} enters by drop pod '{pods.Pod.name}': called in {plan.CallAt(place):0.0}s, out in {plan.OutAt(place):0.0}s");
    }

    // The vehicle object the spawner instantiated; the game hands out the object of its body, which may sit below it.
    private static GameObject UnitRoot(Transform body, P_VehicleSpawner? spawner)
    {
        var root = body;
        while (root.parent != null && (spawner == null || root.parent != spawner.transform))
            root = root.parent;
        return root.gameObject;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene.name == LoadingScene)
            return;
        HoldsInput = false;
        _lancemates = 0;
        Drops.Clear();
    }
}
