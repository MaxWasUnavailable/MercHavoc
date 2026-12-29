using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Piloting;
using MercHavoc.Common.Tactics;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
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
///     Fields the squadmates of the squad deployed on the running contract (<see cref="ContractRun.Deployed" />): once the
///     player's vehicle has spawned in a mission scene (the game raises the spawn and the mission scene's load in either
///     order), each squadmate that can still deploy (<see cref="Squad.Refusal" />) spawns beside it as a player-side AI
///     vehicle with its own loadout, its condition of health (<see cref="UnitHull" />) and its pilot or the base crew
///     (<see cref="CrewOf" />), following the player.
///     Once the mission has ended for the player (the main unit destroyed, the mission failed, extracted, or the contract
///     concluded on the end screen, as when the escape menu's Exit abandons it), the squadmates stand down
///     (<see cref="AiVehicle.StandDown" />) and their outcome is final, however long the result screen stays up. How
///     they came out of the mission is reported (<see cref="Reported" />, <see cref="LastReport" />) when the mission is
///     left, before the contract settles, or when another scene replaces it.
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
    /// <summary>The self-check feature of squadmates.</summary>
    public const string FeatureName = "Squadmates";

    // The game's loading scene, shown between leaving one scene and loading the next.
    private const string LoadingScene = "LoadingScene";

    private static readonly List<Squadmate> Squadmates = [];
    private static ILogger _logger = null!;
    private static bool _inMission;
    private static GameObject? _player;
    private static bool _deployed;

    /// <summary>True if squadmates can deploy: this feature and AI vehicles are available.</summary>
    public static bool IsAvailable => Features.IsEnabled(typeof(SquadDeployment)) && AiVehicles.IsAvailable;

    /// <summary>The squadmates deployed in the current mission: the unit and its AI vehicle.</summary>
    public static IEnumerable<(int UnitId, AiVehicle Ally)> Deployed =>
        Squadmates.Where(l => l.Ally != null).Select(l => (l.UnitId, l.Ally));

    /// <summary>Who flies the squadmate <paramref name="unitId" /> in the current mission; null for a unit that isn't deployed, or without pilot content.</summary>
    public static Crew? CrewOf(int unitId) => Squadmates.FirstOrDefault(l => l.UnitId == unitId)?.Crew;

    /// <summary>
    ///     Ends the squadmates' part in the current mission as its contract concludes, standing down those still in the
    ///     fight, and returns how they came out of it, as the report gives it when the mission is left; null without
    ///     squadmates deployed.
    /// </summary>
    public static SquadReport? Conclude()
    {
        if (Squadmates.Count == 0)
            return null;
        StandDown("the contract concluded");
        return new SquadReport(Squadmates.Select(l => l.Outcome).ToList());
    }

    /// <summary>The report of the last mission with squadmates, or null.</summary>
    public static SquadReport? LastReport { get; private set; }

    /// <summary>Forgets the last report, as it belongs to the mission of the outfit that played it.</summary>
    public static void ClearReport() => LastReport = null;

    /// <summary>
    ///     Raised when a squadmate has spawned: the place to attach the unit's own state, such as its section damage, to
    ///     the AI vehicle.
    /// </summary>
    public static event Action<UnitInstance, AiVehicle>? SquadmateDeployed;

    /// <summary>Raised with how the squadmates came out of a mission, once it is left or replaced.</summary>
    public static event Action<SquadReport>? Reported;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!IsAvailable)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; no squadmates deploy");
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
            _logger.Error("Could not deploy the squad's squadmates", e);
        }
    }

    private static void Deploy(GameObject player)
    {
        var company = ActiveOutfit.Company;
        if (company == null || company.HasEnded || ContractRun.Deployed is not { } squad)
            return;
        SquadOrders.Address(Addressee.All);
        foreach (var refused in squad.Squadmates.Where(id => Squad.Refusal(company, id) != DeployRefusal.None))
            _logger.Warn($"Squadmate #{refused} stays behind: {OutfitSquad.Describe(Squad.Refusal(company, refused))}");
        var units = squad.Squadmates.Where(id => Squad.Refusal(company, id) == DeployRefusal.None).Select(company.Unit).ToList();
        if (units.Count == 0)
            return;

        var items = GameItems.Load();
        foreach (var unit in units)
        {
            var vehicle = items.Find(unit.Chassis) as VehicleItemData;
            if (vehicle == null || vehicle.ItemPrefab == null)
            {
                _logger.Warn($"Squadmate {unit} has chassis '{unit.Chassis}', which the game doesn't have; it stays behind");
                continue;
            }

            try
            {
                var loadout = UnitLoadouts.Build(UnitVehicles.For(unit, vehicle), unit.Loadout, items.All);
                loadout.name = $"MercHavoc squadmate {unit}";
                var ally = AiVehicles.Spawn(loadout, AiVehicles.FreeSpotNear(player.transform.position, GroundSpots.Walkable), UnitSide.Player, player.transform,
                    $"MercHavoc squadmate {unit} ({vehicle.ItemName})");
                ally.Stance = OrderTerms.Of(SquadOrderRules.StartingStance);
                UnitHull.Apply(ally.Health, unit);
                var crew = Man(ally, squad, unit.Id, company);
                Squadmates.Add(new Squadmate(unit.Id, ally, crew));
                _logger.Info($"Deployed squadmate {unit} with {Describe(crew)}");
                Raise(() => SquadmateDeployed?.Invoke(unit, ally), "squadmate deployed");
            }
            catch (Exception e)
            {
                _logger.Error($"Could not deploy squadmate {unit}", e);
            }
        }
    }

    // Has a squadmate shoot, move and pick its fights as well as whoever flies it, with their habit, and returns who does; null, and as
    // spawned, without pilot content.
    private static Crew? Man(AiVehicle ally, Squad squad, int unitId, Company company)
    {
        if (PilotContent.Book is not { Rules: var rules, Habits: var habits })
            return null;
        var crew = squad.CrewOf(unitId, company, rules);
        ally.Habit = crew.Habit == null ? null : habits.Find(crew.Habit).Driving();
        ally.Gunnery = rules.Gunnery(crew.Skills);
        ally.Piloting = (PilotingLevel)crew.Skills.Piloting;
        ally.Tactics = (TacticsLevel)crew.Skills.Tactics;
        return crew;
    }

    private static void OnDestroyed(AiVehicle ally)
    {
        Record(ally);
        if (Squadmates.FirstOrDefault(l => l.Ally == ally) is { } squadmate)
            _logger.Info($"Squadmate #{squadmate.UnitId} was destroyed");
    }

    private static void Record(AiVehicle ally) => Squadmates.FirstOrDefault(l => l.Ally == ally)?.Record();

    // Ends the squadmates' part in the mission: each outcome is recorded one last time and the units leave the fight.
    private static void StandDown(string why)
    {
        var standing = Squadmates.Where(l => !l.Final).ToList();
        if (standing.Count == 0)
            return;

        foreach (var squadmate in standing)
        {
            try
            {
                squadmate.Finish();
                if (squadmate.Ally != null)
                    squadmate.Ally.StandDown();
            }
            catch (Exception e)
            {
                _logger.Error($"Could not stand down squadmate #{squadmate.UnitId}", e);
            }
        }

        _logger.Info($"Squadmates stood down ({why}): {Describe(new SquadReport(standing.Select(l => l.Outcome).ToList()))}");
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
        if (Squadmates.Count == 0)
            return;

        foreach (var squadmate in Squadmates)
            squadmate.Record();
        var report = new SquadReport(Squadmates.Select(l => l.Outcome).ToList());
        Squadmates.Clear();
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

    /// <summary>A report as a line: each squadmate destroyed, or its health and armor left.</summary>
    internal static string Describe(SquadReport report) =>
        string.Join("; ", report.Squadmates.Select(o =>
            $"#{o.UnitId} {(o.Destroyed ? "destroyed" : $"health {o.Health:0%}, armor {o.Armor:0%}")}"));

    /// <summary>Who flies a squadmate, with the levels of their skills.</summary>
    internal static string Describe(Crew? crew) =>
        crew == null ? "nobody" : $"{crew.Pilot?.ToString() ?? crew.Name} {crew.Skills.Gunnery}/{crew.Skills.Piloting}/{crew.Skills.Tactics}";

    private static string Describe()
    {
        var deployed = string.Join(", ", Squadmates.Where(l => l.Ally != null).Select(l => $"#{l.UnitId} {l.Ally.State}, {Describe(l.Crew)}, {l.Ally.Gunnery}, {l.Ally.Habit?.ToString() ?? "no driving habit"}"));
        return $"deployed [{deployed}]; last report {(LastReport == null ? "none" : Describe(LastReport))}";
    }

    // A deployed squadmate and how it stands, kept for the report once its AI vehicle is gone with the scene; the
    // outcome no longer changes once final.
    private sealed class Squadmate
    {
        public Squadmate(int unitId, AiVehicle ally, Crew? crew)
        {
            UnitId = unitId;
            Ally = ally;
            Crew = crew;
            Outcome = new SquadmateOutcome(unitId, false, 1, 1, crew?.Pilot?.Id);
            Record();
        }

        public int UnitId { get; }

        public AiVehicle Ally { get; }

        public Crew? Crew { get; }

        public SquadmateOutcome Outcome { get; private set; }

        public bool Final { get; private set; }

        public void Record()
        {
            if (Final || Ally == null)
                return;
            var status = Ally.Status;
            Outcome = Outcome with { Destroyed = status.Destroyed, Health = status.HealthFraction, Armor = status.ArmorFraction };
        }

        public void Finish()
        {
            Record();
            Final = true;
        }
    }
}
