using System;
using System.Collections.Generic;
using System.Linq;
using DataManager;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Maps;
using MercHavoc.Plugin.Patches;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.Units;
using MercHavoc.Plugin.UI.Native.MissionEnd;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The accepted contract's mission while it is played: launches it on its overridden template mission, records how
///     it ends from the game's events (objectives completed, mission failed, unit destroyed), runs the time limit,
///     counts the enemies destroyed (<see cref="CoreComponentPatch" />), notes whether the main unit was destroyed
///     whatever the ending, keeps the squad's report and the main unit's hull left (<see cref="UnitHull" />), and once
///     the game leaves the mission restores the template and hands the report and outcome to <see cref="OutfitContracts" />.
///     An expired time limit fails the mission through the game's own failure flow.
/// </summary>
/// <remarks>
///     The mission is left through <c>SceneLoadManager.OnExitMission</c> in the game's own flow. Any other scene that
///     replaces the mission (a direct scene load, or the mission scene reloaded in place) ends the run the same way,
///     with the bonus objectives counted while it was played. Leaving with no ending recorded abandons the contract.
///     The escape menu's Exit completes it only when the area is safe (<see cref="RecordExit" />). Once the mission's
///     end screen shows (also after the escape menu's Exit, <see cref="MissionAbandon" />), the run is concluded
///     (<see cref="Conclude" />): what happens in the scene afterwards (the death screen keeps the game running at half
///     speed) no longer counts, and the contract settles with what the screen showed.
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler.OnMissionCompleted))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._missionData))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._objectives))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._active))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.OnMissionFailed))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.FailMission))]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnSelectedMissionSceneLoaded))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.OnExitMission))]
[RequiresMember(typeof(SceneLoadManager), nameof(SceneLoadManager.LoadMissionScene))]
[RequiresMember(typeof(MissionDataManager), nameof(MissionDataManager.SelectMission))]
internal sealed class ContractRun : MonoBehaviour
{
    /// <summary>The self-check feature of contracts.</summary>
    public const string FeatureName = "Contracts";

    /// <summary>The self-check feature of counting destroyed enemies for salvage.</summary>
    public const string SalvageFeatureName = "Salvage";

    // The game's loading scene, shown between leaving one scene and loading the next.
    private const string LoadingScene = "LoadingScene";

    private static ILogger _logger = null!;
    private static Run? _run;
    private GuiGuard? _tab;

    /// <summary>True if the contract feature passed the self-check.</summary>
    public static bool Available { get; private set; }

    /// <summary>True while an accepted contract's mission is loading or being played.</summary>
    public static bool Active => _run != null;

    /// <summary>True once the running contract's mission is concluded (<see cref="Conclude" />) and until it is left.</summary>
    public static bool Concluded => _run?.Concluded != null;

    /// <summary>True while the running contract's mission is being played and not yet concluded.</summary>
    public static bool Playing => _run is { Started: true, Concluded: null };

    /// <summary>The running contract's remaining time in seconds, or null without a running time limit.</summary>
    public static float? RemainingSeconds => _run is { Deadline: { } deadline, Tracker.Ending: null } ? Math.Max(0, deadline - Time.time) : null;

    /// <summary>How the running contract's mission ended, or null while it is open or none is running.</summary>
    public static ContractEnding? Ending => _run?.Tracker.Ending;

    /// <summary>The enemies destroyed in the running contract's mission.</summary>
    public static int Kills => _run?.Kills.Count ?? 0;

    /// <summary>Where the running contract's site is in its loaded mission scene, or null without one.</summary>
    public static Vector2? Site => _run?.Site.Position;

    /// <summary>
    ///     Where the point of the running contract <paramref name="placement" /> names is in its loaded mission scene
    ///     (<see cref="ScenePoints" />), or null without one.
    /// </summary>
    public static Vector2? Point(ForcePlacement placement) => _run?.Points.At(placement);

    /// <summary>The stage of the running contract being played (<see cref="MissionStages.Current" />); 0 before its mission is active or without one.</summary>
    public static int Stage => _run?.Stages.Current ?? 0;

    /// <summary>The site, when an escort of the running contract is brought to it, else null.</summary>
    public static Vector2? EscortSite => Contract is { } contract && contract.Objectives.Any(o => o.ToSite) ? Site : null;

    /// <summary>Raised with the contract once its mission is being played.</summary>
    public static event Action<Contract>? MissionStarted;

    /// <summary>Raised with an enemy destroyed in the running contract's mission.</summary>
    public static event Action<Kill>? Destroyed;

    /// <summary>Raised with the running contract's ending once it is recorded; leaving through the escape menu raises nothing.</summary>
    public static event Action<ContractEnding>? Ended;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        Available = Features.IsEnabled(typeof(ContractRun)) && Features.IsEnabled(typeof(MissionTemplates));
        if (!Available)
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; no contracts are offered");
            return;
        }

        SceneLoadManager.OnSelectedMissionSceneLoaded += OnMissionLoaded;
        SceneLoadManager.OnExitMission += OnExitMission;
        MissionHandler.OnMissionCompleted += OnMissionCompleted;
        PlayerExitHandler.OnMissionFailed += () => Record(ContractEnding.ObjectiveFailed);
        PlayerHealthManager.OnPlayerDeath += OnPlayerDeath;
        SceneManager.sceneLoaded += OnSceneLoaded;
        DebugState.Register("contract-stage", () => _run is { } run ? run.Stages.Current.ToString() : "none");
        DebugState.Register("contract-site", () => _run?.Site.Status() ?? "none");
        DebugState.Register("safe-exit", () => _run?.Exit.Status() ?? "none");
        DebugState.Register("protect-sites", ProtectTarget.Status);
        DebugState.Register("escorted", EscortGroup.Status);
        DebugState.Register("protect-turrets", SiteTurretDrop.Status);
        DebugState.Register("protect-artillery", SiteArtilleryPieces.Status);
        DebugState.Register("protect-guns", SiteGuns.Status);
        SquadDeployment.Reported += report =>
        {
            if (_run != null)
                _run.Squad = report;
        };
        if (!Features.IsEnabled(typeof(CoreComponentPatch)))
            logger.Warn($"Feature '{SalvageFeatureName}' is disabled; destroyed enemies leave no salvage");

        var host = new GameObject("MercHavoc.ContractRun") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<ContractRun>();
    }

    /// <summary>
    ///     Overrides the contract's template mission and loads it through the game's mission flow, with
    ///     <paramref name="squad" /> deployed: its main unit, which must be in the active loadout, and its squadmates.
    /// </summary>
    /// <exception cref="InvalidOperationException">The mission can't be launched; nothing is left overridden.</exception>
    public static void Launch(Contract contract, Squad squad)
    {
        if (_run != null)
            throw new InvalidOperationException("A contract's mission is already running.");
        var mission = MissionTemplates.Find(contract.Mission) ?? throw new InvalidOperationException($"Mission '{contract.Mission}' isn't loaded.");
        var missionManager = Object.FindAnyObjectByType<MissionDataManager>();
        var sceneLoadManager = Object.FindAnyObjectByType<SceneLoadManager>();
        if (missionManager == null || sceneLoadManager == null)
            throw new InvalidOperationException("The game's managers are not loaded yet.");
        var enemyType = contract.Enemies.EnemyType == null ? null : MissionTemplates.FindEnemyType(contract.Enemies.EnemyType);

        var applied = MissionOverride.Apply(mission, contract, enemyType);
        try
        {
            UnitHull.Forget();
            HudNotices.Clear();
            _run = new Run(contract, mission, applied, squad);
            ForceDirector.Begin(contract, _run.SceneName);
            FireSupport.Ready(contract);
            missionManager.SelectMission(mission);
            sceneLoadManager.LoadMissionScene();
        }
        catch
        {
            applied.Restore();
            ForceDirector.End();
            FireSupport.StandDown();
            _run = null;
            throw;
        }

        _logger.Info($"Contract '{contract.Name}' ({contract.Id}) launching mission '{mission.name}': {applied.Describe()}");
    }

    /// <summary>
    ///     Concludes the running contract's mission as its end screen shows: its ending, bonus objectives, kills and the
    ///     units' outcome are final and saved, and the contract settles with them when the mission is left, or on the next
    ///     start if the game is closed before. Returns them, or null when no contract mission is being played.
    /// </summary>
    public static ConcludedRun? Conclude()
    {
        if (_run is not { Started: true } run)
            return null;
        if (run.Concluded != null)
            return run.Concluded;

        run.CountBonusObjectives();
        var squad = SquadDeployment.Conclude() ?? run.Squad;
        run.Concluded = new ConcludedRun(run.Contract, run.Tracker.Report(run.BonusCompleted, run.RestPieces), Outcome(run, squad),
            run.Objectives().GroupBy(o => o.MissionObjectiveData.name).ToDictionary(g => g.Key, g => g.First().State),
            run.Tracker.ExitReason);
        _logger.Info($"Contract '{run.Contract.Name}' concluded: {run.Concluded.Report.Ending}, {run.Concluded.Report.BonusObjectivesCompleted} bonus " +
                     $"objective(s), {run.Concluded.Report.RestPieces} piece(s) beyond the share, {run.Kills.Count} kill(s){(run.MainUnitDestroyed ? ", main unit destroyed" : "")}");
        try
        {
            OutfitContracts.Conclude(run.Concluded.Report, run.Concluded.Outcome);
        }
        catch (Exception e)
        {
            _logger.Error($"Could not keep how the mission of contract '{run.Contract.Name}' ended; closing the game before leaving it abandons the contract", e);
        }

        return run.Concluded;
    }

    /// <summary>
    ///     Records leaving the running contract's mission through the escape menu's Exit: completed only when every
    ///     required objective of the contract is completed and the area is safe (<see cref="EnemyForce.AreaSafe" />
    ///     over the scene's <see cref="EnemySpawns" />: a finite force with nothing armed and no enemy unit alive),
    ///     otherwise abandoned (<see cref="MissionTracker.RecordExit" />). A contract without a force is abandoned. When
    ///     the objectives or the enemies can't be read, the contract is abandoned.
    /// </summary>
    public static void RecordExit()
    {
        if (_run is not { Started: true, Concluded: null } run)
            return;

        ObjectiveOutcomes outcomes;
        MissionEnemies enemies;
        try
        {
            outcomes = Outcomes(run.Objectives().GroupBy(o => o.MissionObjectiveData.name));
            enemies = EnemySpawns.Current();
        }
        catch (Exception e)
        {
            _logger.Error("Could not check the objectives and enemies for the escape menu's Exit; abandoning the contract", e);
            outcomes = new ObjectiveOutcomes([], []);
            enemies = MissionEnemies.Unknown;
        }

        run.Tracker.RecordExit(run.Contract, outcomes, enemies);
        var spawning = enemies.Ongoing switch
        {
            null => "unknown",
            { Count: 0 } => "none",
            var ongoing => string.Join(", ", ongoing)
        };
        _logger.Info($"Contract '{run.Contract.Name}' left through the escape menu's Exit: {run.Tracker.Ending}" +
                     (run.Tracker.ExitReason is { } reason ? $", {reason}" : "") +
                     $". Objectives completed: {List(outcomes.Completed)}, failed: {List(outcomes.Failed)}; " +
                     $"force: {run.Contract.Force?.Id ?? "none"}; still spawning: {spawning}; enemy units alive: {enemies.Alive?.ToString() ?? "unknown"}");
    }

    private static string List(IReadOnlyCollection<string> ids) => ids.Count == 0 ? "none" : string.Join(", ", ids);

    /// <summary>
    ///     The ids of the objectives, grouped by id, that are completed (all of an id's objectives are) and that failed (any
    ///     of them did).
    /// </summary>
    internal static ObjectiveOutcomes Outcomes(IEnumerable<IGrouping<string, MissionObjective>> objectives)
    {
        var byId = objectives.ToList();
        return new ObjectiveOutcomes(
            byId.Where(g => g.All(o => o.State == MissionObjective.ObjectiveState.completed)).Select(g => g.Key).ToList(),
            byId.Where(g => g.Any(o => o.State == MissionObjective.ObjectiveState.failed)).Select(g => g.Key).ToList());
    }

    /// <summary>The contract whose mission is loading or being played, or null.</summary>
    public static Contract? Contract => _run?.Contract;

    /// <summary>The squad deployed on the contract whose mission is loading or being played, or null.</summary>
    public static Squad? Deployed => _run?.Deployed;

    /// <summary>True when <paramref name="scene" /> is the accepted contract's mission scene, loaded for its mission to be played.</summary>
    public static bool IsLoading(Scene scene) => _run is { Started: false } run && scene.name == run.SceneName;

    /// <summary>The running contract's mission handler, or null when none is running or its scene isn't loaded.</summary>
    public static MissionHandler? Handler() => _run?.Handler();

    /// <summary>The running contract's mission objectives in the loaded scene; empty when none is running.</summary>
    public static MissionObjective[] Objectives() => _run?.Objectives() ?? [];

    /// <summary>Counts an enemy destroyed in the running contract's mission, for the debrief and the salvage.</summary>
    public static void RecordKill(Kill kill)
    {
        if (_run is not { Started: true, Concluded: null } run)
            return;
        run.Kills.Add(kill);
        _logger.Info($"Contract '{run.Contract.Name}': destroyed {kill.Name} ({run.Kills.Count} so far)");
        Destroyed?.Invoke(kill);
    }

    /// <summary>Sets the running contract's remaining time, for testing the time limit.</summary>
    public static void SetRemainingSeconds(float seconds)
    {
        if (_run is not { Started: true })
            throw new InvalidOperationException("No contract mission is being played.");
        _run.Deadline = Time.time + seconds;
    }

    /// <summary>
    ///     Completes the targets of the running contract's objectives being played (of a staged contract, the stage's) through
    ///     the game's objective flow: the required ones, of one with a share only the share, and with <paramref name="bonus" /> all of them. For testing;
    ///     returns the number of objectives.
    /// </summary>
    public static int CompleteObjectives(bool bonus)
    {
        if (_run is not { Started: true } run)
            throw new InvalidOperationException("No contract mission is being played.");

        var ids = run.Contract.Objectives.Where(o => o.Required || bonus).Select(o => o.Id).ToHashSet();
        var objectives = run.Objectives()
            .Where(o => ids.Contains(o.MissionObjectiveData.name) && (!run.Contract.IsStaged || o.State == MissionObjective.ObjectiveState.active)).ToList();
        var shares = objectives.ToDictionary(o => o, o => ShareTarget.Of(o.MissionObjectiveData.name));
        foreach (var target in objectives.Where(o => shares[o] == null).SelectMany(o => o.Targets ?? []).Where(t => t != null && t is not RestTarget && !t.TargetCompleted))
            target.OnTargetComplete();
        foreach (var share in shares.Values.Where(s => s != null))
            share!.Complete(bonus);
        return objectives.Count;
    }

    /// <summary>
    ///     Fails the targets of the running contract's objective <paramref name="id" /> through the game's objective flow.
    ///     For testing; returns the number of targets failed.
    /// </summary>
    public static int FailObjective(string id)
    {
        if (_run is not { Started: true } run)
            throw new InvalidOperationException("No contract mission is being played.");
        var targets = run.Objectives().Where(o => o.MissionObjectiveData.name == id)
            .SelectMany(o => o.Targets ?? []).Where(t => t != null && !t.TargetCompleted && !t.TargetFailed).ToList();
        foreach (var target in targets)
            target.OnTargetFailed();
        return targets.Count;
    }

    private static void OnMissionLoaded(MissionData mission)
    {
        if (_run == null)
            return;
        if (mission != _run.Mission)
        {
            _logger.Warn($"Mission '{mission.name}' loaded instead of contract mission '{_run.Mission.name}'");
            return;
        }

        _run.Started = true;
        MissionStarted?.Invoke(_run.Contract);
        if (_run.ObjectivesMissing)
            Record(ContractEnding.ObjectiveFailed);
        if (_run.Contract.TimeLimitSeconds is { } limit)
            _run.Deadline = Time.time + limit;

        var handler = _run.Handler();
        var objectives = _run.Objectives().Select(o => $"{o.MissionObjectiveData.name} ({o.State})");
        _logger.Info($"Contract mission loaded: handler '{(handler == null ? "none" : handler.name)}' " +
                     $"active={(handler != null && handler._active)}, objectives {string.Join(", ", objectives)}" +
                     $"{(_run.Deadline == null ? "" : $", time limit {_run.Contract.TimeLimitSeconds}s")}");
    }

    private static void OnMissionCompleted(MissionData mission)
    {
        if (_run != null && mission == _run.Mission)
            Record(ContractEnding.Completed);
    }

    // The main unit counts as destroyed whatever the ending, also on the way out after the objectives are done.
    private static void OnPlayerDeath()
    {
        if (_run is { Started: true, Concluded: null } run && !run.MainUnitDestroyed)
        {
            run.MainUnitDestroyed = true;
            _logger.Info($"Contract '{run.Contract.Name}': the main unit was destroyed");
        }

        Record(ContractEnding.UnitLost);
    }

    private static void Record(ContractEnding ending)
    {
        if (_run is not { Started: true, Concluded: null } run || run.Tracker.Ending != null)
            return;
        run.Tracker.Record(ending);
        _logger.Info($"Contract '{run.Contract.Name}' mission ended: {ending}");
        Ended?.Invoke(ending);
    }

    private static void OnExitMission()
    {
        if (_run == null)
            return;
        _run.CountBonusObjectives();
        End("the mission was left");
    }

    // The first load of the contract's mission scene gets its site, guns and the objectives the game mode adds, before its mission
    // handler starts. Any other single-mode scene load but the loading scene means the mission scene is gone without the game's
    // exit flow.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (_run == null || mode != LoadSceneMode.Single || scene.name == LoadingScene)
            return;
        if (!_run.Started && scene.name == _run.SceneName)
        {
            AddObjectives(_run);
            return;
        }

        _logger.Warn($"Scene '{scene.name}' replaced the mission of contract '{_run.Contract.Name}' without the mission exit");
        End($"scene '{scene.name}' was loaded");
    }

    // Without its added objectives the mission could complete without them, and without its site an escort would drive on to
    // the mission's own end, so a failure to add them fails the mission through the game's defeat flow before its handler
    // starts; the ending is recorded once the run has started.
    private static void AddObjectives(Run run)
    {
        if (run.ObjectivesAdded)
            return;
        run.ObjectivesAdded = true;
        try
        {
            run.Stages.Stand(run.Objectives());
        }
        catch (Exception e)
        {
            _logger.Error($"Contract '{run.Contract.Name}': could not put the targets of its later objectives on the map; they appear with their stage", e);
        }

        try
        {
            SiteGuns.Place(run.Contract);
        }
        catch (Exception e)
        {
            _logger.Error($"Contract '{run.Contract.Name}': could not place its guns; it is played without them", e);
        }

        try
        {
            BuiltMap.RequireWhole();
            run.Site.Prepare(run.Objectives());
            ShareTarget.Prepare(run.Contract, run.Objectives(), _logger);
            if (run.Override.Added.Count == 0)
                return;
            var handler = run.Handler();
            if (handler == null)
                throw new InvalidOperationException($"The mission scene has no handler for '{run.Mission.name}'.");
            ContractObjectives.Inject(handler, run.Contract, run.Override.Added, _logger);
            return;
        }
        catch (Exception e)
        {
            _logger.Error($"Contract '{run.Contract.Name}': could not prepare the mission for it; the mission fails", e);
        }

        run.ObjectivesMissing = true;
        try
        {
            PlayerExitHandler.FailMission();
        }
        catch (Exception e)
        {
            _logger.Error("Could not fail the mission", e);
        }
    }

    // Restores the template mission and settles the contract with what the run recorded.
    private static void End(string why)
    {
        var run = _run!;
        _run = null;
        ForceDirector.End();
        FireSupport.StandDown();
        run.Override.Restore();
        _logger.Info($"Restored mission '{run.Mission.name}' after contract '{run.Contract.Name}': {why}");
        try
        {
            OutfitContracts.Settle(run.Concluded?.Report ?? run.Tracker.Report(run.BonusCompleted, run.RestPieces), run.Concluded?.Outcome ?? Outcome(run, run.Squad));
        }
        catch (Exception e)
        {
            _logger.Error($"Could not settle contract '{run.Contract.Name}'", e);
        }
    }

    private static MissionOutcome Outcome(Run run, SquadReport? squad) =>
        new(run.MainUnitId, run.MainUnitDestroyed, squad?.Squadmates ?? [], run.Kills.ToList(), run.Contract.SalvageSharePercent,
            UnitHull.MainUnitHull(run.MainUnitId));

    private void Update()
    {
        if (_run is not { Started: true, Concluded: null } run)
            return;

        run.CountBonusObjectives();
        run.Site.Update();
        if (run.Handler() is { } handler && handler != null)
            run.Stages.Update(handler, run.Objectives());
        run.Exit.Update(run.Tracker, run.Objectives);
        if (run.Deadline is not { } deadline || run.Tracker.Ending != null || Time.time < deadline)
            return;

        _logger.Info($"Contract '{run.Contract.Name}': the time limit ran out");
        Record(ContractEnding.TimeLimitExpired);
        try
        {
            PlayerExitHandler.FailMission();
        }
        catch (Exception e)
        {
            _logger.Error("Could not fail the mission after the time limit ran out", e);
        }
    }

    private void OnGUI() => (_tab ??= new GuiGuard(_logger, "the contract tab", DrawTab)).Run();

    private static void DrawTab()
    {
        if (_run is not { Started: true, Concluded: null } run || ModalScreen.AnyOpen)
            return;

        var clock = RemainingSeconds is { } seconds ? ContractClock.Read(seconds) : null;
        var ending = run.Tracker.Ending is { } recorded ? Formats.Capitalised(EndingText.Ending(recorded)) : null;
        ContractTab.Draw(run.Contract.Name, clock, ending);
    }

    private sealed class Run(Contract contract, MissionData mission, MissionOverride applied, Squad deployed)
    {
        private MissionHandler? _handler;

        public Contract Contract { get; } = contract;
        public Squad Deployed { get; } = deployed;
        public int? MainUnitId => Deployed.Main;
        public bool MainUnitDestroyed { get; set; }
        public List<Kill> Kills { get; } = [];
        public SquadReport? Squad { get; set; }
        public MissionData Mission { get; } = mission;
        public string SceneName { get; } = mission.MapData == null ? "" : mission.MapData.MissionScene;
        public MissionOverride Override { get; } = applied;
        public MissionTracker Tracker { get; } = new();
        public MissionStages Stages { get; } = new(contract, _logger);
        public SceneSite Site { get; } = new(contract, _logger);
        public ScenePoints Points { get; } = new(contract, _logger);
        public SafeExit Exit { get; } = new(contract, _logger);
        public bool Started { get; set; }
        public bool ObjectivesAdded { get; set; }
        public bool ObjectivesMissing { get; set; }
        public float? Deadline { get; set; }
        public ConcludedRun? Concluded { get; set; }

        // The contract's bonus objectives completed and the pieces done beyond a share so far, kept for when the scene is gone
        // before the run ends.
        public int BonusCompleted { get; private set; }
        public int RestPieces { get; private set; }

        public MissionHandler? Handler()
        {
            if (_handler == null)
                _handler = Object.FindObjectsByType<MissionHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .FirstOrDefault(h => h._missionData == Mission);
            return _handler == null ? null : _handler;
        }

        public MissionObjective[] Objectives()
        {
            var handler = Handler();
            return handler == null ? [] : handler._objectives.Where(o => o != null && o.MissionObjectiveData != null).ToArray();
        }

        public void CountBonusObjectives()
        {
            if (Handler() == null)
                return;
            BonusCompleted = Objectives().Count(o => o.State == MissionObjective.ObjectiveState.completed &&
                                                     Contract.Bonuses.Any(c => c.Id == o.MissionObjectiveData.name));
            if (Contract.Rest?.Spec!.Rest is { } rest && ShareTarget.Of(rest.Of) is { } share)
                RestPieces = rest.Done(share.Tally());
        }
    }
}

