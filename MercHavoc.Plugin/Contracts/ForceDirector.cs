using System;
using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Allies;
using MercHavoc.Allies.Sides;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Squads;
using Units.ComponentSystem;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Fields the running contract's force (<see cref="Contract.Force" />) in its mission. Once the mission's scene is
///     loaded it decides the <see cref="ForcePlan" />: the force's unit groups are looked up by asset name among the loaded
///     <see cref="UnitGroupData" />, imported units' among them (<see cref="UnitImports" />), and its variants in
///     <see cref="UnitVariants.Current" /> while AI vehicles can be spawned (the variant part). While the plan replaces the
///     map's spawning (<see cref="ReplacesMapSpawning" />), <see cref="Patches.AICommandSectorPatch" /> and
///     <see cref="Patches.AICommandWavesPatch" /> switch the game's budget spawning and waves off.
/// </summary>
/// <remarks>
///     <para>
///         Once the player's unit is in the scene, the force's start spawns are fielded (<see cref="ForceRoster" />): each
///         copy of a squad spawns its groups at one <see cref="SectorSpawnPoint" /> (<see cref="SectorSpawnPoint.Spawn" />
///         past its player-distance switch, the site picked by <see cref="SpawnSites" />) and is handed to a sector
///         (<see cref="AICommandSector.AssignUnitGroup" />), which sends it to a defend point, as the game does with its
///         own groups. <see cref="ForceOrder.Defend" /> groups are <see cref="UnitGroupType.Defense" />, which sectors
///         keep; the other orders' groups are <see cref="UnitGroupType.Attack" />, which sectors move to the sectors the
///         player is in. Convoy and escort copies spawn at their route's start and steer themselves (the convoy part). A
///         spawn that enters by drop pod (<see cref="ForceEntry.Pod" />) spawns its groups where its pod lands once it opens.
///     </para>
///     <para>
///         A copy is destroyed once none of its groups has a living unit (<see cref="EnemyUnits.In" />: a
///         <see cref="CoreComponent" /> or an enemy-side AI vehicle); its respawn, if it has one, comes after the delay while
///         the mission is played. A copy whose units escaped (the convoy part) leaves the field for good instead.
///         <see cref="Spawn" /> fields further copies, for reinforcements.
///     </para>
///     <para>
///         The units of copies of target spawns (<see cref="ForceSpawn.Target" />) and of tagged spawns
///         (<see cref="ForceSpawn.Tag" />), and the largest unit of each tagged group (<see cref="ForceSpawn.GroupTags" />;
///         by <see cref="CoreComponent._maxHealth" />, the first of equals), are tracked as <see cref="Targets" /> from when
///         they are fielded, by the instance
///         id of their core or vehicle (<see cref="EnemyUnit.Id" />); one counts as destroyed once its death has run (its
///         <see cref="CoreComponent" />'s, or its vehicle's <see cref="HealthHandler.OnDeath" />) or it is gone. Destroy
///         objectives read them through <see cref="Tally" /> and <see cref="Counted" />.
///     </para>
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(AICommand), nameof(AICommand._sectors))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorSpawnPoints))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector._sectorDefendPoints))]
[RequiresMember(typeof(AICommandSector), nameof(AICommandSector.AssignUnitGroup))]
[RequiresMember(typeof(WaveSpawnArea), nameof(WaveSpawnArea._spawnPoints))]
[RequiresMember(typeof(WaveSpawnArea), nameof(WaveSpawnArea._connectedSectors))]
[RequiresMember(typeof(SectorSpawnPoint), nameof(SectorSpawnPoint.Spawn))]
[RequiresMember(typeof(UnitGroup), nameof(UnitGroup.UnitValue))]
[RequiresMember(typeof(UnitGroup), nameof(UnitGroup.UnitGroupType))]
[RequiresMember(typeof(UnitGroupData), nameof(UnitGroupData.Prefab))]
[RequiresMember(typeof(UnitGroupData), nameof(UnitGroupData.UnitCost))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._exitObject))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._maxHealth))]
internal sealed partial class ForceDirector : MonoBehaviour
{
    /// <summary>The self-check feature of contract forces.</summary>
    public const string FeatureName = "Contract forces";

    // Seconds to wait for the player's unit, and for it to leave its drop pod, before the start spawns are fielded without it.
    private const float PlayerWait = 15f;

    // Seconds between checks for destroyed copies.
    private const float CheckInterval = 1f;

    // What objectives counting the force read when it can't field what they count.
    private static readonly TargetTally Unfieldable = new(0, 0, Unfieldable: true);

    private static ILogger _logger = null!;
    private static Field? _field;

    private float _nextCheck;

    /// <summary>True while the running contract's force replaces the map's own spawning in its loaded mission scene.</summary>
    public static bool ReplacesMapSpawning => _field?.PlanInScene() is { ReplacesMapSpawning: true };

    /// <summary>
    ///     The target units of the running contract's force, which its elimination objectives count
    ///     (<see cref="Patches.EliminationTargetPatch" />), while the force is fielded and has targets that aren't given up
    ///     (<see cref="ForceTargets.GivenUp" />); null otherwise, when elimination counts the game's score.
    /// </summary>
    public static ForceTargets? Targets =>
        _field is { Force.HasTargets: true, Targets.GivenUp: false } running && running.PlanInScene() is { Mode: not ForceMode.MapSpawning }
            ? running.Targets
            : null;

    /// <summary>
    ///     The units of the running contract's force that a destroy objective of <paramref name="tag" /> counts
    ///     (<see cref="ForceTargets.Tally" />): unfieldable when no force is being fielded (none, the feature off, or it
    ///     stopped after an error), when it falls back to the map's own spawning, can't be fielded at all
    ///     (<see cref="ForceMode.Unfielded" />) or has no such spawn; null until the force is planned in the mission scene.
    /// </summary>
    public static TargetTally? Tally(string? tag)
    {
        if (_field == null)
            return Unfieldable;
        return _field.PlanInScene() switch
        {
            null => null,
            { FieldsForce: false } => Unfieldable,
            _ => _field.Force.Fields(tag) ? _field.Targets.Tally(tag) with { Coming = _field.Coming(tag) } : Unfieldable
        };
    }

    /// <summary>
    ///     All the units of the running contract's force, for a protect objective until cleared: the units fielded so far
    ///     and destroyed; unfieldable when no force is being fielded (none, or the feature is off), when it falls back to the
    ///     map's own spawning or can't be fielded at all, or when its start is in the field with no unit fielded and nothing can bring one in any more
    ///     (<see cref="Ongoing" />); null until the force is planned in the mission scene.
    /// </summary>
    public static TargetTally? Fielding()
    {
        if (_field == null)
            return Unfieldable;
        return _field.PlanInScene() switch
        {
            null => null,
            { FieldsForce: false } => Unfieldable,
            _ when !_field.Started => new TargetTally(0, 0),
            _ => new TargetTally(_field.FieldedUnits, _field.FieldedUnits - _field.Units().Count,
                Unfieldable: _field.FieldedUnits == 0 && Ongoing().Count == 0)
        };
    }

    /// <summary>The living units in the field that an objective of <paramref name="tag" /> counts, in the order they were fielded.</summary>
    public static IReadOnlyList<EnemyUnit> Counted(string? tag) => _field?.Counted(tag) ?? [];

    /// <summary>At most how many units of <paramref name="force" /> an objective of <paramref name="tag" /> counts at once.</summary>
    public static int MostCounted(ContractForce force, string? tag) => force.MostCounted(tag, Field.GroupUnits, Field.Cap.Max);

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        if (!Features.IsEnabled(typeof(ForceDirector)))
            logger.Warn($"Feature '{FeatureName}' is disabled; contracts with a force field the map's own spawning");
        DebugState.Register("contract-force", () => _field?.Summary() ?? "none");
        DebugState.Register("contract-force-targets", () => _field?.TargetStatus() ?? "none");

        var host = new GameObject("MercHavoc.ForceDirector") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<ForceDirector>();
    }

    /// <summary>Prepares to field <paramref name="contract" />'s force, if it has one, in the mission scene <paramref name="scene" />.</summary>
    public static void Begin(Contract contract, string scene)
    {
        _field?.DropGoals();
        _field = null;
        if (contract.Force is not { } force)
            return;
        if (!Features.IsEnabled(typeof(ForceDirector)))
        {
            _logger.Warn($"Contract '{contract.Name}': feature '{FeatureName}' is disabled; force '{force.Id}' falls back to the map's own spawning");
            return;
        }

        _field = new Field(contract, force, scene);
    }

    /// <summary>Stops fielding the running contract's force.</summary>
    public static void End()
    {
        if (_field != null)
        {
            _logger.Info($"Force '{_field.Force.Id}' done: {_field.Summary()}");
            _field.DropGoals();
        }

        _field = null;
    }

    /// <summary>
    ///     Fields <see cref="ForceSpawn.Count" /> copies of <paramref name="spawn" /> in the running mission; returns the
    ///     number of groups spawned.
    /// </summary>
    /// <exception cref="InvalidOperationException">No force is being fielded.</exception>
    public static int Spawn(ForceSpawn spawn)
    {
        if (_field is not { Started: true } field)
            throw new InvalidOperationException("No contract force is in the field.");
        return field.Roster.Field(spawn).Sum(field.SpawnCopy);
    }

    /// <summary>
    ///     What still brings in the force's enemies: its start while it isn't fielded yet, copies coming down in drop pods,
    ///     copies that can still respawn and armed reinforcements. A force that can't be fielded at all, or whose variants
    ///     failed to spawn, lists that too, so the area is never safe.
    /// </summary>
    public static IReadOnlyList<string> Ongoing()
    {
        if (_field?.PlanInScene() is not { Mode: not ForceMode.MapSpawning } plan)
            return [];
        if (plan.Mode == ForceMode.Unfielded)
            return [$"force '{_field.Force.Id}' can't be fielded"];
        if (!_field.Started)
            return [$"force '{_field.Force.Id}' start"];
        return _field.Landings()
            .Concat(_field.Missed)
            .Concat(_field.Roster.Alive.Where(c => c.CanRespawn).Concat(_field.Roster.Pending.Select(p => p.Copy))
                .Select(c => $"force respawn '{c.Spawn.Squad}' #{c.Id}"))
            .Concat(_field.ArmedReinforcements()).ToList();
    }

    /// <summary>The running contract's force in the field, for testing.</summary>
    public static string Status() => _field?.Status() ?? "No contract force is being fielded";

    /// <summary>The running mission of <paramref name="contract" /> now, with its force if one is being fielded.</summary>
    public static MissionSnapshot Snapshot(Contract contract) => _field?.Snapshot() ?? MissionWatch.Snapshot(contract);

    /// <summary>The living units of the force's groups in the field.</summary>
    public static IReadOnlyList<EnemyUnit> Units() => _field?.Units() ?? [];

    /// <summary>Counts a sector spawn the director refused.</summary>
    public static void CountRefusedSpawn()
    {
        if (_field != null)
            _field.RefusedSpawns++;
    }

    /// <summary>Counts a wave the director refused.</summary>
    public static void CountRefusedWave()
    {
        if (_field != null)
            _field.RefusedWaves++;
    }

    /// <summary>The unit group asset names loaded now, with the data of each.</summary>
    public static Dictionary<string, UnitGroupData> LoadedGroups() =>
        Resources.FindObjectsOfTypeAll<UnitGroupData>().Where(g => g != null)
            .GroupBy(g => g.name).ToDictionary(g => g.Key, g => g.First());

    private void Update()
    {
        if (_field == null || !ContractRun.Playing)
            return;

        try
        {
            if (_field.PlanInScene() is not { FieldsForce: true })
                return;
            if (!_field.Started)
            {
                _field.TryStart();
                return;
            }

            _field.Reinforce();
            if (Time.time < _nextCheck)
                return;
            _nextCheck = Time.time + CheckInterval;
            _field.CheckCopies();
            _field.CheckTargets();
        }
        catch (Exception e)
        {
            _logger.Error($"Force '{_field.Force.Id}' failed; it fields nothing more", e);
            _field.DropGoals();
            _field = null;
        }
    }

    private sealed partial class Field(Contract contract, ContractForce force, string scene)
    {
        private readonly Dictionary<int, List<GameObject>> _groups = new();
        private readonly Dictionary<int, int> _load = new();
        private readonly HashSet<string> _warned = [];
        private readonly List<CountedUnit> _targetUnits = [];
        private Dictionary<string, UnitGroupData> _data = new();
        private ForcePlan? _plan;
        private float? _playingSince;

        public ContractForce Force { get; } = force;
        public ForceRoster Roster { get; } = new(force);
        public ForceTargets Targets { get; } = new();
        public bool Started { get; private set; }
        public int SpawnedGroups { get; private set; }
        public int RefusedSpawns { get; set; }
        public int RefusedWaves { get; set; }

        // The plan, decided the first time it is needed once the mission scene is loaded; null before.
        public ForcePlan? PlanInScene()
        {
            if (_plan != null || !SceneManager.GetSceneByName(scene).isLoaded)
                return _plan;

            try
            {
                _data = LoadedGroups();
                var variants = UnitVariants.Current.All.Where(EnemyVehicles.CanSpawn).Select(v => v.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                _plan = ForcePlan.For(Force, _data.Keys, variants);
            }
            catch (Exception e)
            {
                _logger.Error($"Could not plan force '{Force.Id}'", e);
                _plan = new ForcePlan(Force.Variants.Count > 0 ? ForceMode.Unfielded : ForceMode.MapSpawning, "it could not be planned");
            }

            var reason = _plan.Reason == null ? "" : $": {_plan.Reason}";
            if (_plan.Mode == ForceMode.Unfielded)
            {
                _logger.Warn($"Contract '{contract.Name}': force '{Force.Id}' can't be fielded{reason}; the map's own spawning stays off and " +
                             "the objectives counting the force can't be completed");
                return _plan;
            }

            _logger.Info(_plan.Mode switch
            {
                ForceMode.Fielded => $"Contract '{contract.Name}' fields force '{Force.Id}' instead of the map's own spawning",
                ForceMode.Ambient => $"Contract '{contract.Name}' fields force '{Force.Id}' alongside the map's own spawning{reason}",
                _ => $"Contract '{contract.Name}': force '{Force.Id}' falls back to the map's own spawning{reason}"
            });
            return _plan;
        }

        public void TryStart()
        {
            _playingSince ??= Time.time;
            if ((PlayerUnit.Position() == null || SquadDrop.HoldsInput) && Time.time - _playingSince < PlayerWait)
                return;
            if (Object.FindAnyObjectByType<AICommand>() == null)
            {
                _logger.Warn($"Force '{Force.Id}': the mission has no AI command; nothing is fielded");
                Started = true;
                CheckStartTargets();
                return;
            }

            Started = true;
            var copies = Roster.Start();
            var guards = copies.Where(c => c.Spawn is { Order: ForceOrder.Guard, At.Kind: ForcePlacementKind.Objectives }).ToList();
            var patrols = copies.Where(c => c.Spawn.Order == ForceOrder.Patrol).ToList();
            var groups = copies.Except(guards).Except(patrols).Sum(SpawnCopy) + WithPickets(guards, patrols).Sum(SpawnCopy);
            _logger.Info($"Force '{Force.Id}' fielded its start: {Roster.Alive.Count} squad(s), {groups} group(s); {TargetStatus()}");
            CheckStartTargetsOnceLanded();
            StartSchedule();
        }

        public void CheckCopies()
        {
            CheckGoals();
            var time = Time.timeSinceLevelLoad;
            foreach (var copy in Roster.Alive.ToList().Where(c => !Landing(c.Id) && Destroyed(c.Id)))
            {
                _groups.Remove(copy.Id);
                if (EscapedOf(copy.Id) is var escaped and > 0)
                {
                    Roster.Withdraw(copy.Id);
                    _logger.Info($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' #{copy.Id} left the field, {escaped} unit(s) escaped");
                    continue;
                }

                Roster.Destroyed(copy.Id, time);
                _logger.Info($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' #{copy.Id} destroyed" +
                             (copy.CanRespawn ? $", respawning in {copy.Spawn.Respawn!.DelaySeconds:0.#}s" : ""));
            }

            var due = Roster.Due(time, Living(), Cap, CopyUnits, out var held, AllyGroup.Living);
            foreach (var copy in due)
                SpawnCopy(copy);
            foreach (var copy in held)
                LogHeld($"respawn of squad '{copy.Spawn.Squad}' #{copy.Id}", CopyUnits(copy));
        }

        // The most force units alive at once: the recipes' maxLiving.
        public static LivingCap Cap => ContractRules.Recipes is { } recipes ? new LivingCap(recipes.Guardrails.MaxLiving) : LivingCap.Default;

        // The force's units alive and those in drop pods still coming down.
        private int Living() => Units().Count + _landing.Values.Sum(l => l.Units);

        // The living units against the cap: "12/30", or "12 and 3 allies/30".
        private string LivingOfCap() => $"{Living()}{(AllyGroup.Living is > 0 and var allies ? $" and {allies} allies" : "")}/{Cap.Max}";

        private int SpawnUnits(ForceSpawn spawn) => spawn.Count * spawn.Groups.Sum(GroupUnits);

        private int CopyUnits(ForceCopy copy) => copy.Spawn.Groups.Sum(GroupUnits);

        // The units a unit group spawns: its catalogue entry's count, else one, as for a variant.
        public static int GroupUnits(string group) =>
            ContractRules.Content?.Factions.SelectMany(f => f.Units).FirstOrDefault(u => u.Group == group)?.Units ?? 1;

        // Logs the first time a spawn waits for room under the cap.
        private void LogHeld(string what, int size) =>
            _logger.Info($"Force '{Force.Id}': {what} ({size} unit(s)) is held, living {LivingOfCap()}");

        // Spawns one copy's groups at one site, on its post at the objectives, on open ground ahead of the player's unit, on
        // hidden spots in a duel, or drops them in a pod near a site or post; returns the number of groups spawned or coming down.
        public int SpawnCopy(ForceCopy copy)
        {
            if (StartsHidden && EnterHidden(copy) is { } hidden)
                return hidden;
            var column = InColumn(copy.Spawn.Order);
            var plan = column ? null : PlanPost(copy.Spawn);
            var ahead = copy.Spawn is { At.Kind: ForcePlacementKind.Ahead, Entry: ForceEntry.Ground } ? EntryAhead() : null;
            var site = column ? RouteStart() : Site(SiteOf(copy.Spawn), copy.Spawn.Order, plan?.Post ?? ahead);
            if (site != null && copy.Spawn.Entry == ForceEntry.Pod && DropCopy(copy, site, plan) is { } dropping)
                return dropping;
            var player = PlayerUnit.Position() is { } unit ? ScenePlaces.ToVector(unit) : (Numerics.Vector2?)null;
            if (site != null && (plan != null && GuardPosts.CanEnter(ScenePlaces.ToVector(plan.Post), player) ? plan.Post : ahead) is { } spot)
                return Enter(copy, site, (prefab, _) => Object.Instantiate(prefab, spot + Random.insideUnitCircle * EntrySpread,
                    Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))), spot, plan);
            return Enter(copy, site, site == null ? null : (prefab, _) => site.Point.Spawn(prefab, ignoreEnabled: true),
                site == null ? Vector2.zero : site.Point.transform.position, plan);
        }

        // Spawns one copy's groups with spawn (by prefab and place among the copy's groups), and its variants near at, or each
        // on its place's of the spots when given, hands the groups to the site's sector and gives a guarding or patrolling
        // copy its post (the posts part); returns the number of groups and vehicles spawned. A copy that spawns nothing is
        // withdrawn, so it neither counts as destroyed nor respawns. marked is the wave area a squad on spots stands round.
        private int Enter(ForceCopy copy, Site? site, Func<GameObject, int, GameObject?>? spawn, Vector2 at, PostPlan? plan,
            IReadOnlyList<Vector2>? spots = null, WaveSpawnArea? marked = null)
        {
            var missed = Enumerable.Range(0, copy.Spawn.Groups.Count).Where(i => ForceUnit.Variant(copy.Spawn.Groups[i]) != null).ToList();
            var groups = site == null || spawn == null ? new Dictionary<int, GameObject>() : SpawnGroups(copy, site, spawn, at, spots, out missed);
            var spawned = groups.Values.ToList();
            if (missed.Count > 0)
                Miss(copy, missed);
            if (spawned.Count == 0)
            {
                Roster.Withdraw(copy.Id);
                _groups.Remove(copy.Id);
                Warn($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' could not be spawned ({(site == null ? "no spawn point" : "no group spawned")}); " +
                     "its copies are given up");
                return 0;
            }

            _groups[copy.Id] = spawned;
            TrackTargets(copy, groups);
            FormColumn(copy, spawned);
            Post(copy, at, plan);
            NoteAssault(copy, at);
            CopySpawned(spawned, spots != null ? marked : plan == null || at == (Vector2)site!.Point.transform.position ? site!.Area : null);
            _load[site!.Key] = (_load.TryGetValue(site.Key, out var load) ? load : 0) + spawned.Count;
            SpawnedGroups += spawned.Count;
            _logger.Info($"Force '{Force.Id}': spawned squad '{copy.Spawn.Squad}' #{copy.Id}{(copy.Life > 0 ? $" (respawn {copy.Life})" : "")} " +
                         $"at {site.Name} ({copy.Spawn.Order}): {string.Join(", ", spawned.Select(g => g.name))}");
            return spawned.Count;
        }

        // Spawns the copy's groups with spawn and its variants near at or on their spots, by their places among the spawn's
        // groups; missed are the places of the variants that failed to spawn.
        private Dictionary<int, GameObject> SpawnGroups(ForceCopy copy, Site site, Func<GameObject, int, GameObject?> spawn, Vector2 at,
            IReadOnlyList<Vector2>? spots, out List<int> missed)
        {
            var spawned = new Dictionary<int, GameObject>();
            missed = [];
            for (var place = 0; place < copy.Spawn.Groups.Count; place++)
            {
                var name = copy.Spawn.Groups[place];
                if (ForceUnit.Variant(name) is { } variant)
                {
                    if (SpawnVariant(variant, spots?[place] ?? AiVehicles.FreeSpotNear(at, GroundSpots.Walkable)) is { } vehicle)
                        spawned[place] = vehicle;
                    else
                        missed.Add(place);
                    continue;
                }

                if (!_data.TryGetValue(name, out var data) || data.Prefab == null)
                    continue;
                var group = spawn(data.Prefab, place);
                if (group == null)
                    continue;
                spawned[place] = group;
                if (Target is { } faction)
                {
                    UnitDamage.Scale(group, weapon => faction.WeaponDamageOf(name, weapon));
                    UnitHealth.Scale(group, faction.UnitHealthOf(name));
                }

                if (group.TryGetComponent<UnitGroup>(out var unitGroup) && site.Sector != null)
                {
                    unitGroup.UnitValue = data.UnitCost;
                    unitGroup.UnitGroupType = Holds(copy.Spawn.Order) ? UnitGroupType.Defense : UnitGroupType.Attack;
                    site.Sector.AssignUnitGroup(unitGroup);
                }
            }

            return spawned;
        }

        public string Summary() =>
            $"{_plan?.Mode.ToString() ?? "unplanned"}, {(Started ? "started" : "not started")}, {Roster.Alive.Count} squad(s) alive, " +
            $"{Roster.Pending.Count} respawn(s) pending, {SpawnedGroups} group(s) spawned, refused {RefusedSpawns} map spawn(s) and {RefusedWaves} wave(s)";

        public string Status()
        {
            var ours = _groups.Values.SelectMany(g => g).Where(g => g != null).ToHashSet();
            var others = Object.FindObjectsByType<UnitGroup>(FindObjectsSortMode.None).Count(g => !ours.Contains(g.gameObject) && Alive(g.gameObject));
            var enemies = EnemyUnits.Living().Count();
            var lines = new List<string>
            {
                $"Force '{Force.Id}' of contract '{contract.Name}': {Summary()}{(_plan?.Reason is { } reason ? $" ({reason})" : "")}",
                $"Armed: {Roster.Armed}; groups in the scene: {ours.Count(Alive)} of the force alive, {others} other(s) alive; " +
                $"enemy units alive: {enemies}, {Units().Count} of the force; mission time {Time.timeSinceLevelLoad:0}s"
            };
            lines.Add(TargetStatus());
            lines.AddRange(Roster.Alive.Select(c =>
                $"  #{c.Id} '{c.Spawn.Squad}' life {c.Life}: {(_groups.TryGetValue(c.Id, out var g) ? g.Count(Alive) : 0)} group(s) alive{EscortedDistance(c)}"));
            lines.AddRange(Roster.Pending.Select(p => $"  #{p.Copy.Id} '{p.Copy.Spawn.Squad}' respawns at {p.At:0}s"));
            lines.AddRange(Landings().Select(l => $"  {l}"));
            lines.AddRange(PostStatus());
            lines.AddRange(ShellingStatus());
            lines.Add(HeldStatus());
            lines.AddRange(ConvoyStatus());
            lines.AddRange(ScheduleStatus());
            return string.Join("\n", lines);
        }

        public IReadOnlyList<EnemyUnit> Units() =>
            _groups.Values.SelectMany(g => g).Where(g => g != null).SelectMany(EnemyUnits.In).ToList();

        private bool Destroyed(int copy) => !_groups.TryGetValue(copy, out var groups) || !groups.Any(Alive);

        private static bool Alive(GameObject group) => group != null && EnemyUnits.In(group).Any();

        // Counts the units of a fielded copy, its groups by their places, as targets if its spawn is one, by its tag if it has
        // one, and the largest unit of each group by the group's.
        private void TrackTargets(ForceCopy copy, IReadOnlyDictionary<int, GameObject> groups)
        {
            var all = copy.Spawn.Target || copy.Spawn.Tag != null;
            foreach (var (place, group) in groups)
            {
                var units = EnemyUnits.In(group).ToList();
                var mark = copy.Spawn.GroupTags?[place];
                var marked = mark == null ? null : units.OrderByDescending(u => u.Core == null ? 0f : u.Core._maxHealth).FirstOrDefault();
                if (marked != null)
                    Targets.Mark(mark!, marked.Id);
                if (all)
                    Targets.Fielded(copy, units.Select(u => u.Id));
                _targetUnits.AddRange(units.Where(u => all || u == marked)
                    .Select(u => new CountedUnit(u, copy.Spawn.Target, new[] { copy.Spawn.Tag, u == marked ? mark : null }.OfType<string>().Distinct().ToList())));
            }
        }

        // True while units a destroy objective of tag counts can still be fielded.
        public bool Coming(string? tag) =>
            !Started || Roster.Alive.Any(c => Landing(c.Id) && c.Spawn.Counts(tag)) ||
            _schedule != null && Force.Reinforcements.Any(r => r.Spawn.Counts(tag)) &&
            _schedule.Pending.Select(p => p.Reinforcement).Concat(_schedule.Waiting).Any(r => r.Spawn.Counts(tag));

        // Counts the target and tagged units destroyed since the last check.
        public void CheckTargets()
        {
            foreach (var gone in _targetUnits.Where(u => !u.Unit.Alive).ToList())
            {
                _targetUnits.Remove(gone);
                if (!Targets.Destroy(gone.Unit.Id))
                    continue;
                if (gone.Target)
                    _logger.Info($"Force '{Force.Id}': target {Targets.Destroyed}/{Targets.Total} destroyed" +
                                 (Targets.Eliminated ? "; every target is destroyed" : ""));
                foreach (var tag in gone.Tags)
                {
                    var tally = Targets.Tally(tag);
                    _logger.Info($"Force '{Force.Id}': '{tag}' unit {tally.Destroyed}/{tally.Fielded} destroyed");
                }
            }
        }

        // Gives the targets up when the start has targets but none was fielded, so elimination stays reachable, and marks
        // the tags of start spawns none of which was fielded and no reinforcement carries, so their destroy objectives fail.
        private void CheckStartTargets()
        {
            if (Targets.StartFielded(Force.Start, Force.Reinforcements.Select(r => r.Spawn)))
                _logger.Warn($"Force '{Force.Id}': none of its start targets was fielded; elimination objectives count the game's score");
            foreach (var tag in Targets.UnfieldableTags)
                _logger.Warn($"Force '{Force.Id}': none of its '{tag}' spawns was fielded and none can be; their destroy objectives fail");
        }

        public IReadOnlyList<EnemyUnit> Counted(string? tag) =>
            _targetUnits.Where(u => (tag == null ? u.Target : u.Tags.Contains(tag)) && u.Unit.Alive).Select(u => u.Unit).ToList();

        public string TargetStatus()
        {
            var targets = !Force.HasTargets ? "Targets: none; elimination objectives count the game's score"
                : Targets.GivenUp ? "Targets: none fielded; elimination objectives count the game's score"
                : $"Targets: {Targets.Destroyed}/{Targets.Total} destroyed";
            var tags = Force.Start.Concat(Force.Reinforcements.Select(r => r.Spawn)).SelectMany(s => s.Tags).Distinct().Select(Tagged);
            return string.Join("; ", tags.Prepend(targets));

            string Tagged(string tag)
            {
                var tally = Targets.Tally(tag);
                return tally.Unfieldable ? $"'{tag}' unfieldable" : $"'{tag}' {tally.Destroyed}/{tally.Fielded} destroyed";
            }
        }

        // The placement whose sites a spawn uses: its own, but near the player's unit for a pod ahead of it.
        private static ForcePlacement SiteOf(ForceSpawn spawn) =>
            spawn is { At.Kind: ForcePlacementKind.Ahead, Entry: ForceEntry.Pod } ? new ForcePlacement(ForcePlacementKind.NearPlayer) : spawn.At;

        // The clear ground a squad enters on that meets the player's unit on its way to where its cargo is delivered
        // (WayOut), joined to it and clear of the standing protect sites; null, with a warning, when the map has none, and
        // null while the unit carries nothing.
        private Vector2? EntryAhead()
        {
            if (PlayerUnit.Position() is not { } player || RecoverTarget.Delivery() is not { } delivery || MapBounds.Current is not { } map)
                return null;
            var guarded = Guarded();
            var ground = map.Grid(GroundStep, GroundMargin).Where(g => guarded.All(s => Numerics.Vector2.Distance(g, s) >= SpawnSites.MinSiteDistance));
            var entry = WayOut.Entry(ground, ToVector(player), ScenePlaces.ToVector(delivery), Units().Select(u => ScenePlaces.ToVector(u.Position)).ToList(),
                spot => GroundSpots.Joined(ToUnity(spot), player) && GroundSpots.Clear(ToUnity(spot), PostClearance));
            if (entry is not { } at)
            {
                Warn($"Force '{Force.Id}': no clear ground ahead of the player's unit; spawning over the sectors");
                return null;
            }

            _logger.Info($"Force '{Force.Id}': entry ahead at ({at.X:0}, {at.Y:0}), {Vector2.Distance(ToUnity(at), delivery):0} from the delivery point, " +
                         $"which is {Vector2.Distance(player, delivery):0} from the player's unit");
            return ToUnity(at);
        }

        // Where a copy spawns: the sites of the placement, with the nearest one to its anchor (for a copy placed at the
        // objectives, its post; for one ahead of the player's unit, its entry) or spread over sectors, kept clear of the
        // standing protect sites, a holding copy's sector defend points included.
        private Site? Site(ForcePlacement at, ForceOrder order = ForceOrder.Defend, Vector2? post = null)
        {
            var (sectorSites, waveSites) = Sites();

            var playerPosition = PlayerUnit.Position() is { } player ? ToVector(player) : new Numerics.Vector2(float.MaxValue, float.MaxValue);
            var guarded = Guarded();
            var holding = Holds(order);
            Site? Nearest(IReadOnlyList<Site> sites, Vector3? anchor, string what)
            {
                if (anchor is { } position)
                    return sites.Count == 0 ? null : sites[SpawnSites.Nearest(Positions(sites, holding), playerPosition, ToVector(position), guarded)];
                Warn($"Force '{Force.Id}': {what} not found; spawning over the sectors");
                return Spread(sectorSites);
            }

            Site? Spread(IReadOnlyList<Site> sites) =>
                sites.Count == 0 ? null : sites[SpawnSites.Spread(Positions(sites, holding), playerPosition, _load, n => Random.Range(0, n), guarded,
                    order == ForceOrder.Assault && ProtectTarget.ShelledSites().Any() ? SpawnSites.MinAssaultPlayerDistance : SpawnSites.MinPlayerDistance)];

            var all = sectorSites.Concat(waveSites).ToList();
            switch (at.Kind)
            {
                case ForcePlacementKind.Sector:
                    var named = sectorSites.Where(s => string.Equals(s.Sector!.name, at.Target, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (named.Count > 0)
                        return Spread(named);
                    Warn($"Force '{Force.Id}': sector '{at.Target}' not found; spawning over the sectors");
                    return Spread(sectorSites);
                case ForcePlacementKind.WaveArea:
                    if (waveSites.Count > 0)
                        return Spread(waveSites);
                    Warn($"Force '{Force.Id}': the map has no wave areas; spawning over the sectors");
                    return Spread(sectorSites);
                case ForcePlacementKind.NearObjective:
                    return Nearest(all, Anchor(at), $"objective '{at.Target}'");
                case ForcePlacementKind.NearExtraction:
                    return Nearest(all, Anchor(at), "the extraction");
                case ForcePlacementKind.NearPlayer:
                    return Nearest(all, Anchor(at), "the player's unit");
                case ForcePlacementKind.Objectives when post is { } near:
                    return Nearest(all, near, "the objectives");
                case ForcePlacementKind.Ahead when post is { } entry:
                    return Nearest(sectorSites, entry, "the way out");
                case ForcePlacementKind.Site:
                    return Nearest(all, Anchor(at), "the site");
                case ForcePlacementKind.AroundSites when post is { } battery:
                    return Nearest(all, battery, "the guns' ground");
                case ForcePlacementKind.Points or ForcePlacementKind.Point:
                    return Nearest(all, Anchor(at), "the contract's point");
                default:
                    return Spread(sectorSites);
            }
        }

        // True for the orders whose groups hold a place, which sectors keep as they keep their defending groups.
        private static bool Holds(ForceOrder order) => order is ForceOrder.Defend or ForceOrder.Guard or ForceOrder.Patrol or ForceOrder.Hold or ForceOrder.Shell;

        // The place a placement is near: its objective, the extraction, the player's unit, the ground ahead of it (it itself
        // without cargo), the site or a point; null for the others, or when the place isn't found.
        private static Vector3? Anchor(ForcePlacement at)
        {
            switch (at.Kind)
            {
                case ForcePlacementKind.NearObjective:
                    return ObjectivePosition(at.Target);
                case ForcePlacementKind.NearExtraction:
                    var handler = ContractRun.Handler();
                    return handler == null || handler._exitObject == null ? null : handler._exitObject.transform.position;
                case ForcePlacementKind.NearPlayer:
                    return PlayerUnit.Position();
                case ForcePlacementKind.Ahead when PlayerUnit.Position() is { } player && RecoverTarget.Delivery() is { } delivery:
                    return ToUnity(WayOut.Ahead(ToVector(player), ScenePlaces.ToVector(delivery), PodLanding.Reach));
                case ForcePlacementKind.Ahead:
                    return PlayerUnit.Position();
                case ForcePlacementKind.Site:
                    return ContractRun.Site;
                case ForcePlacementKind.Points or ForcePlacementKind.Point:
                    return ContractRun.Point(at);
                default:
                    return null;
            }
        }

        private void Warn(string message)
        {
            if (_warned.Add(message))
                _logger.Warn(message);
        }

        private static Vector3? ObjectivePosition(string? id)
        {
            var objective = ContractRun.Objectives().FirstOrDefault(o => o.MissionObjectiveData.name == id);
            if (objective == null || (objective.Targets ?? []).Any(t => t is PlacedTarget { IsPlaced: false } or ProtectTarget { IsPlaced: false }))
                return null;
            var target = (objective._objectiveObjects ?? []).FirstOrDefault(o => o != null);
            return target == null ? objective.transform.position : target.transform.position;
        }

        // The sector a wave area's group joins: one of the area's connected sectors, else the sector nearest the point.
        private static AICommandSector? WaveSector(WaveSpawnArea area, SectorSpawnPoint point, IReadOnlyList<AICommandSector> sectors)
        {
            var connected = (area._connectedSectors ?? []).Where(s => s != null).ToList();
            var candidates = connected.Count > 0 ? connected : sectors;
            return candidates.OrderBy(s => (s.transform.position - point.transform.position).sqrMagnitude).FirstOrDefault();
        }

        // The sites as Core spawn sites; with holding, each with the defend points of the sector its groups join.
        private static IReadOnlyList<SpawnSite> Positions(IReadOnlyList<Site> sites, bool holding = false) =>
            sites.Select(s => new SpawnSite(s.Key, ToVector(s.Point.transform.position), holding ? DefendPoints(s.Sector) : null)).ToList();

        private static IReadOnlyList<Numerics.Vector2> DefendPoints(AICommandSector? sector) =>
            sector == null ? [] : (sector._sectorDefendPoints ?? []).Where(p => p != null).Select(p => ToVector(p.transform.position)).ToList();

        // The standing sites of the running contract's protect objectives, which spawns keep clear of.
        private static IReadOnlyCollection<Numerics.Vector2> Guarded() =>
            ProtectTarget.StandingSites().Select(s => new Numerics.Vector2(s.x, s.y)).ToList();

        private static Numerics.Vector2 ToVector(Vector3 position) => new(position.x, position.y);
    }

    // A unit in the field that is a target or counted by tags.
    private sealed class CountedUnit(EnemyUnit unit, bool target, IReadOnlyList<string> tags)
    {
        public EnemyUnit Unit { get; } = unit;
        public bool Target { get; } = target;
        public IReadOnlyList<string> Tags { get; } = tags;
    }

    // A spawn point, the sector its groups join, its sector's or wave area's key for spreading, and its name for the log.
    private sealed class Site(SectorSpawnPoint point, AICommandSector? sector, int key, string name, WaveSpawnArea? area = null)
    {
        public WaveSpawnArea? Area { get; } = area;
        public SectorSpawnPoint Point { get; } = point;
        public AICommandSector? Sector { get; } = sector;
        public int Key { get; } = key;
        public string Name { get; } = name;
    }
}
