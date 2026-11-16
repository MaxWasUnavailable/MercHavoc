using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     Fields the active outfit's squad: once the player's vehicle has spawned in a mission scene (the game raises the
///     spawn and the mission scene's load in either order), each lancemate that can deploy
///     (<see cref="Squad.Deployable" />), up to the running contract's <see cref="Core.Contracts.Contract.MaxSquadmates" />,
///     spawns beside it as a player-side AI vehicle with its own loadout and its condition of health
///     (<see cref="UnitHull" />), following the player.
///     Once the mission has ended for the player (the main unit destroyed, the mission failed, extracted, or the contract
///     concluded on the end screen, as when the escape menu's Exit abandons it), the lancemates stand down
///     (<see cref="AiVehicle.StandDown" />) and their outcome is final, however long the result screen stays up. How
///     they came out of the mission is reported (<see cref="Reported" />, <see cref="LastReport" />) when the mission is
///     left, before the contract settles, or when another scene replaces it. The squad itself is the outfit's
///     (<see cref="OutfitSquad" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(P_VehicleSpawner), nameof(P_VehicleSpawner.OnPlayerSpawned))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnMissionSceneLoaded))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnExitMission))]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFailed))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFinish))]
internal static class SquadDeployment
{
    /// <summary>The self-check feature of lancemates.</summary>
    public const string FeatureName = "Lancemates";

    // The game's loading scene, shown between leaving one scene and loading the next.
    private const string LoadingScene = "LoadingScene";

    private static readonly List<Lancemate> Lancemates = [];
    private static ILogger _logger = null!;
    private static bool _inMission;
    private static GameObject? _player;
    private static bool _deployed;

    /// <summary>True if lancemates can deploy: this feature and AI vehicles are available.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(SquadDeployment)) && AiVehicles.IsAvailable;

    /// <summary>The lancemates deployed in the current mission: the unit and its AI vehicle.</summary>
    public static IEnumerable<(int UnitId, AiVehicle Ally)> Deployed =>
        Lancemates.Where(l => l.Ally != null).Select(l => (l.UnitId, l.Ally));

    /// <summary>
    ///     Ends the lancemates' part in the current mission as its contract concludes, standing down those still in the
    ///     fight, and returns how they came out of it, as the report gives it when the mission is left; null without
    ///     lancemates deployed.
    /// </summary>
    public static SquadReport? Conclude()
    {
        if (Lancemates.Count == 0)
            return null;
        StandDown("the contract concluded");
        return new SquadReport(Lancemates.Select(l => l.Outcome).ToList());
    }

    /// <summary>The report of the last mission with lancemates, or null.</summary>
    public static SquadReport? LastReport { get; private set; }

    /// <summary>Forgets the last report, as it belongs to the mission of the outfit that played it.</summary>
    public static void ClearReport() => LastReport = null;

    /// <summary>
    ///     Raised when a lancemate has spawned: the place to attach the unit's own state, such as its section damage, to
    ///     the AI vehicle.
    /// </summary>
    public static event Action<UnitInstance, AiVehicle>? LancemateDeployed;

    /// <summary>Raised with how the lancemates came out of a mission, once it is left or replaced.</summary>
    public static event Action<SquadReport>? Reported;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; no lancemates deploy");
            return;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneLoadManager.OnMissionSceneLoaded += () =>
        {
            _inMission = true;
            DeploySafely();
        };
        SceneLoadManager.OnExitMission += () => Report("the mission was left");
        PlayerHealthManager.OnPlayerDeath += () => StandDown("the main unit was destroyed");
        PlayerExitHandler.OnMissionFailed += () => StandDown("the mission failed");
        PlayerExitHandler.OnMissionFinish += () => StandDown("the mission was finished");
        P_VehicleSpawner.OnPlayerSpawned += player =>
        {
            _player = player;
            DeploySafely();
        };
        AiVehicles.Damaged += Record;
        AiVehicles.Destroyed += OnDestroyed;
        DebugState.Register("squad", Describe);
    }

    private static void DeploySafely()
    {
        if (_deployed || !_inMission || _player == null)
            return;
        _deployed = true;
        try
        {
            Deploy(_player);
        }
        catch (Exception e)
        {
            _logger.Error("Could not deploy the squad's lancemates", e);
        }
    }

    private static void Deploy(GameObject player)
    {
        var company = ActiveOutfit.Company;
        if (!MercMode.State.IsActive || company == null || company.HasEnded)
            return;
        var cap = ContractRun.Contract?.MaxSquadmates ?? Squad.MaxLancemates;
        var units = OutfitSquad.Squad.Deployable(company, cap);
        SquadOrders.Address(null);
        var behind = OutfitSquad.Squad.Deployable(company).Skip(units.Count).ToList();
        if (behind.Count > 0)
            _logger.Info($"The contract takes at most {cap} squadmate(s); {string.Join(", ", behind)} {(behind.Count == 1 ? "stays" : "stay")} behind");
        if (units.Count == 0)
            return;

        var items = GameItems.Load();
        foreach (var unit in units)
        {
            var vehicle = items.Find(unit.Chassis) as VehicleItemData;
            if (vehicle == null || vehicle.ItemPrefab == null)
            {
                _logger.Warn($"Lancemate {unit} has chassis '{unit.Chassis}', which the game doesn't have; it stays behind");
                continue;
            }

            try
            {
                var loadout = UnitLoadouts.Build(UnitVehicles.For(unit, vehicle), unit.Loadout, items.All);
                loadout.name = $"MercHavoc lancemate {unit}";
                var ally = AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(player.transform.position), UnitSide.Player, player.transform,
                    $"MercHavoc lancemate {unit} ({vehicle.ItemName})");
                UnitHull.Apply(ally.Health, unit);
                Lancemates.Add(new Lancemate(unit.Id, ally));
                _logger.Info($"Deployed lancemate {unit}");
                Raise(() => LancemateDeployed?.Invoke(unit, ally), "lancemate deployed");
            }
            catch (Exception e)
            {
                _logger.Error($"Could not deploy lancemate {unit}", e);
            }
        }
    }

    private static void OnDestroyed(AiVehicle ally)
    {
        Record(ally);
        if (Lancemates.FirstOrDefault(l => l.Ally == ally) is { } lancemate)
            _logger.Info($"Lancemate #{lancemate.UnitId} was destroyed");
    }

    private static void Record(AiVehicle ally) => Lancemates.FirstOrDefault(l => l.Ally == ally)?.Record();

    // Ends the lancemates' part in the mission: each outcome is recorded one last time and the units leave the fight.
    private static void StandDown(string why)
    {
        var standing = Lancemates.Where(l => !l.Final).ToList();
        if (standing.Count == 0)
            return;

        foreach (var lancemate in standing)
        {
            try
            {
                lancemate.Finish();
                if (lancemate.Ally != null)
                    lancemate.Ally.StandDown();
            }
            catch (Exception e)
            {
                _logger.Error($"Could not stand down lancemate #{lancemate.UnitId}", e);
            }
        }

        _logger.Info($"Lancemates stood down ({why}): {Describe(new SquadReport(standing.Select(l => l.Outcome).ToList()))}");
    }

    // A single-mode scene load other than the loading scene ends the mission scene, with or without the mission exit.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene.name == LoadingScene)
            return;
        _inMission = false;
        _player = null;
        _deployed = false;
        Report($"scene '{scene.name}' was loaded");
    }

    private static void Report(string why)
    {
        if (Lancemates.Count == 0)
            return;

        foreach (var lancemate in Lancemates)
            lancemate.Record();
        var report = new SquadReport(Lancemates.Select(l => l.Outcome).ToList());
        Lancemates.Clear();
        LastReport = report;
        _logger.Info($"Squad report ({why}): {Describe(report)}");
        Raise(() => Reported?.Invoke(report), "squad report");
    }

    private static void Raise(Action raise, string what)
    {
        try
        {
            raise();
        }
        catch (Exception e)
        {
            _logger.Error($"A {what} handler failed", e);
        }
    }

    /// <summary>A report as a line: each lancemate destroyed, or its health and armor left.</summary>
    internal static string Describe(SquadReport report) =>
        string.Join("; ", report.Lancemates.Select(o =>
            $"#{o.UnitId} {(o.Destroyed ? "destroyed" : $"health {o.Health:0%}, armor {o.Armor:0%}")}"));

    private static string Describe()
    {
        var deployed = string.Join(", ", Deployed.Select(d => $"#{d.UnitId} {d.Ally.State}"));
        return $"deployed [{deployed}]; last report {(LastReport == null ? "none" : Describe(LastReport))}";
    }

    // A deployed lancemate and how it stands, kept for the report once its AI vehicle is gone with the scene; the
    // outcome no longer changes once final.
    private sealed class Lancemate
    {
        public Lancemate(int unitId, AiVehicle ally)
        {
            UnitId = unitId;
            Ally = ally;
            Outcome = new LancemateOutcome(unitId, false, 1, 1);
            Record();
        }

        public int UnitId { get; }

        public AiVehicle Ally { get; }

        public LancemateOutcome Outcome { get; private set; }

        public bool Final { get; private set; }

        public void Record()
        {
            if (Final || Ally == null)
                return;
            var status = Ally.Status;
            Outcome = new LancemateOutcome(UnitId, status.Destroyed, status.HealthFraction, status.ArmorFraction);
        }

        public void Finish()
        {
            Record();
            Final = true;
        }
    }
}
