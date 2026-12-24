using System.Collections.Generic;
using System.Linq;
using DataManager;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Maps;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The game's missions as contract templates. A contract is played on its template mission's <c>MissionData</c>,
///     overridden in place (<see cref="MissionOverride" />): each map's <c>MissionHandler</c> activates only for the
///     <c>MissionData</c> it references, so the asset itself must carry the contract's terms.
/// </summary>
[Feature(ContractRun.FeatureName)]
[RequiresMember(typeof(MissionDataManager), nameof(MissionDataManager._missionData))]
internal static class MissionTemplates
{
    // The name of the game's objective type of every escort.
    private const string EscortType = "Escort Tortoise";

    private static MissionDataManager? _manager;

    // Kept while the outfit's session has it: finding it searches every loaded object.
    private static MissionDataManager? Manager
    {
        get
        {
            if (_manager == null || !_manager.gameObject.activeInHierarchy)
                _manager = Object.FindAnyObjectByType<MissionDataManager>();
            return _manager;
        }
    }

    /// <summary>The game's mission with asset name <paramref name="name" />, or null if missions aren't loaded or there is none.</summary>
    public static MissionData? Find(string name)
    {
        var manager = Manager;
        return manager == null ? null : manager._missionData.Missions.FirstOrDefault(m => m != null && m.name == name);
    }

    /// <summary>True once the game's missions are loaded.</summary>
    public static bool Loaded => Manager != null;

    /// <summary>The enemy type asset named <paramref name="name" />, or null.</summary>
    public static EnemyTypeData? FindEnemyType(string name) =>
        Resources.FindObjectsOfTypeAll<EnemyTypeData>().FirstOrDefault(e => e.name == name);

    /// <summary>
    ///     The names of the enemy type assets loaded now, for checking templates (<see cref="Problems(ContractTemplate, ContractContent, ISet{string})" />).
    ///     Reading them searches every loaded object, so a board reads them once; which are loaded differs between boards.
    /// </summary>
    public static ISet<string> EnemyTypeNames() => new HashSet<string>(Resources.FindObjectsOfTypeAll<EnemyTypeData>().Select(e => e.name));

    /// <summary>The problems of <paramref name="template" /> against the game's missions and the loaded <paramref name="enemyTypes" />.</summary>
    public static IReadOnlyList<string> Problems(ContractTemplate template, ContractContent content, ISet<string> enemyTypes)
    {
        var mission = Find(template.Mission);
        if (mission == null)
            return [$"mission '{template.Mission}' not found"];

        var problems = template.Objectives.SelectMany(o => ObjectiveProblems(mission, o.Id, o.Required, o.Spec, o.Stage, o.ToSite, template.Layout)).ToList();
        problems.AddRange(MapLayouts.Problems(template.Layout, mission));
        problems.AddRange(template.Targets
            .Where(t => t != template.Native)
            .Select(content.Faction)
            .Where(f => f?.EnemyType != null && !enemyTypes.Contains(f.EnemyType))
            .Select(f => $"enemy type '{f!.EnemyType}' not found"));
        return problems;
    }

    /// <summary>The problems of <paramref name="contract" /> against the game's missions and enemy types.</summary>
    public static IReadOnlyList<string> Problems(Contract contract)
    {
        var mission = Find(contract.Mission);
        if (mission == null)
            return [$"mission '{contract.Mission}' not found"];

        var problems = contract.Objectives.SelectMany(o => ObjectiveProblems(mission, o.Id, o.Required, o.Spec, o.Stage, o.ToSite, contract.Layout)).ToList();
        problems.AddRange(MapLayouts.Problems(contract.Layout, mission));
        problems.AddRange(contract.UnfieldedObjectives()
            .Select(o => o.Spec!.CountsUnits
                ? $"objective '{o.Id}' is a {o.Spec.Kind} objective, but the contract's force fields fewer than the {o.Spec.NeedsUnits} unit(s) it needs"
                : $"objective '{o.Id}' is a Protect objective until cleared, but the contract fields no finite force"));
        if (contract.Enemies.EnemyType is { } enemyType && FindEnemyType(enemyType) == null)
            problems.Add($"enemy type '{enemyType}' not found");
        return problems;
    }

    /// <summary>
    ///     The objectives <paramref name="contract" /> is posted with, without the hidden ones, as the mission HUD names them
    ///     (the objective type's localized name, else its <c>Name</c>), with duplicates merged. An objective the game doesn't
    ///     have keeps the contract's own label.
    /// </summary>
    public static IReadOnlyList<ObjectiveLine> ObjectiveLines(Contract contract) => ObjectiveSummary.Lines(HudObjectives(contract).Where(o => !o.Hidden));

    /// <summary>
    ///     The objectives of <paramref name="contract" />, each labelled as the mission HUD names it, unless that leaves
    ///     objectives with different contract labels named alike (<see cref="ObjectiveLabels.AsOnTheHud" />); an
    ///     objective the game doesn't have keeps the contract's own label. An objective the game mode adds is named as the
    ///     HUD names it when it activates (<see cref="ObjectiveCheck.Label" />: a survive objective with its full time).
    /// </summary>
    public static IReadOnlyList<ContractObjective> HudObjectives(Contract contract)
    {
        var mission = Find(contract.Mission);
        var data = mission?.GetMissionObjectives().Where(o => o != null).ToList() ?? [];
        var added = contract.Objectives.Where(o => o.Spec != null).ToDictionary(o => o.Id, o => ObjectiveCheck.For(o).Label);
        return ObjectiveLabels.AsOnTheHud(contract.Objectives,
            id => added.TryGetValue(id, out var label) ? label : HudName(data.FirstOrDefault(d => d.name == id)));
    }

    // Mirrors HudObjectiveItem: the type's localized name when it has one, else its Name.
    private static string? HudName(MissionObjectiveData? objective)
    {
        var type = objective == null ? null : objective.ObjectiveTypeData;
        if (type == null)
            return null;
        var name = type.Name;
        if (!type.LocalizedNameString.IsEmpty && type.LocalizedNameString.GetLocalizedString() is { Length: > 0 } localized)
            name = localized;
        return string.IsNullOrEmpty(name) ? null : name;
    }

    private static IEnumerable<string> ObjectiveProblems(MissionData mission, string id, bool required, ObjectiveSpec? spec, int stage, bool toSite, string? layout)
    {
        var objective = mission.GetMissionObjectives().FirstOrDefault(o => o != null && o.name == id);
        if (spec != null)
        {
            if (!ContractObjectives.Available)
                yield return $"objective '{id}' is a {spec.Kind} objective, but feature '{ContractObjectives.FeatureName}' is disabled";
            if (spec.CountsUnits && !Features.IsEnabled(typeof(ForceDirector)))
                yield return $"objective '{id}' is a {spec.Kind} objective, but feature '{ForceDirector.FeatureName}' is disabled";
            if (spec.Protect is { UntilCleared: true } && !Features.IsEnabled(typeof(ForceDirector)))
                yield return $"objective '{id}' is a Protect objective until cleared, but feature '{ForceDirector.FeatureName}' is disabled";
            if (objective != null)
                yield return $"objective '{id}' has a kind, but mission '{mission.name}' has an objective of that name";
            if (spec.Protect?.Structures is { } structures && mission.GetMissionObjectives().All(o => o == null || o.name != structures))
                yield return $"objective '{id}' protects the structures of objective '{structures}', which mission '{mission.name}' doesn't have";
        }
        else if (objective == null)
            yield return $"objective '{id}' not found in mission '{mission.name}'";
        else if ((objective.ObjectiveType == MissionObjectiveData.ObjectiveTypes.Main) != required)
            yield return $"objective '{id}' is a {objective.ObjectiveType} objective; the template has it as {(required ? "required" : "a bonus")}";
        var escort = spec == null && objective != null && objective.ObjectiveTypeData != null && objective.ObjectiveTypeData.Name == EscortType;
        if (escort && stage > 1)
            yield return $"objective '{id}' is an escort, which can't wait for stage {stage}";
        if (escort && MapLayouts.Find(layout) is { Escort.Count: 0 })
            yield return $"objective '{id}' is an escort, for which map layout '{layout}' has no way";
        if (toSite && objective != null && !escort)
            yield return $"objective '{id}' has escortTo, but isn't an escort";
    }
}

/// <summary>
///     A contract's terms written onto its template mission's <c>MissionData</c>: difficulty, spawn and point limit
///     modifiers, enemy type, and the objective groups. The groups are the stages of a staged contract; otherwise the
///     mission's own narrowed to the contract's objectives (empty groups dropped), with the objectives the game mode adds
///     (<see cref="ContractObjectives" />) in the first group, or in a group of their own when none is left. The mission's own
///     objectives have a copy of their type with the marks of their task (<see cref="ObjectiveMarks" />). The objective
///     groups are replaced with new lists rather than edited, and <see cref="Restore" /> puts every overridden value back and
///     destroys the added objectives' data and the copies.
/// </summary>
internal sealed class MissionOverride
{
    private readonly MissionData _mission;
    private readonly int _difficulty;
    private readonly float _spawnModifier;
    private readonly float _pointLimitModifier;
    private readonly EnemyTypeData _enemyType;
    private readonly List<MissionData.ObjectivesGroup> _objectiveGroups;
    private readonly List<(MissionObjectiveData Objective, ObjectiveTypeData Type)> _marked = [];

    private MissionOverride(MissionData mission)
    {
        _mission = mission;
        _difficulty = mission.MissionDifficulty;
        _spawnModifier = mission.SpawnModifier;
        _pointLimitModifier = mission.PointLimitModifier;
        _enemyType = mission.EnemyTypeData;
        _objectiveGroups = mission.ObjectiveGroups;
    }

    /// <summary>
    ///     Writes <paramref name="contract" />'s terms onto <paramref name="mission" />. The contract's modifiers multiply
    ///     the mission's own, so missions tuned up by the game stay tuned up. When it fails partway, everything written so
    ///     far is restored before the exception is thrown on.
    /// </summary>
    public static MissionOverride Apply(MissionData mission, Contract contract, EnemyTypeData? enemyType)
    {
        var applied = new MissionOverride(mission);
        try
        {
            applied.Write(contract, enemyType);
        }
        catch
        {
            applied.Restore();
            throw;
        }

        return applied;
    }

    private void Write(Contract contract, EnemyTypeData? enemyType)
    {
        var mission = _mission;
        mission.MissionDifficulty = contract.Difficulty;
        mission.SpawnModifier = _spawnModifier * (float)contract.Enemies.SpawnModifier;
        mission.PointLimitModifier = _pointLimitModifier * (float)contract.Enemies.PointLimitModifier;
        if (enemyType != null)
            mission.EnemyTypeData = enemyType;
        CreateObjectives(contract);
        mission.ObjectiveGroups = contract.IsStaged ? Stages(contract) : NarrowedGroups(contract);
    }

    // A group per stage of the contract, of the mission's own objectives and the added ones.
    private List<MissionData.ObjectivesGroup> Stages(Contract contract)
    {
        var all = _objectiveGroups.SelectMany(g => g.Objectives ?? []).Where(o => o != null).Distinct().Concat(Added).ToList();
        return Enumerable.Range(1, contract.Objectives.Max(o => o.Stage))
            .Select(stage => contract.Objectives.Where(o => o.Stage == stage).Select(o => o.Id).ToHashSet())
            .Select(ids => new MissionData.ObjectivesGroup { Objectives = all.Where(o => ids.Contains(o.name)).ToList() })
            .ToList();
    }

    // The mission's groups with the contract's objectives, the added ones in the first.
    private List<MissionData.ObjectivesGroup> NarrowedGroups(Contract contract)
    {
        var objectives = contract.Objectives.Select(o => o.Id).ToHashSet();
        var groups = _objectiveGroups
            .Select(group => new MissionData.ObjectivesGroup
            {
                AllowTemporaryExtraction = group.AllowTemporaryExtraction,
                Objectives = (group.Objectives ?? []).Where(o => o != null && objectives.Contains(o.name)).ToList()
            })
            .Where(group => group.Objectives.Count > 0)
            .ToList();
        if (groups.Count == 0)
            groups.Add(new MissionData.ObjectivesGroup { Objectives = [] });
        groups[0].Objectives.AddRange(Added);
        return groups;
    }

    /// <summary>The data of the objectives the game mode adds to the mission, in the contract's order.</summary>
    public IReadOnlyList<MissionObjectiveData> Added { get; private set; } = [];

    /// <summary>Puts the mission's own values back.</summary>
    public void Restore()
    {
        _mission.MissionDifficulty = _difficulty;
        _mission.SpawnModifier = _spawnModifier;
        _mission.PointLimitModifier = _pointLimitModifier;
        _mission.EnemyTypeData = _enemyType;
        _mission.ObjectiveGroups = _objectiveGroups;
        foreach (var data in Added)
            ContractObjectives.Destroy(data);
        Added = [];
        foreach (var (objective, type) in _marked)
        {
            Object.Destroy(objective.ObjectiveTypeData);
            objective.ObjectiveTypeData = type;
        }

        _marked.Clear();
    }

    // Creates the data of the objectives the game mode adds from the mission's types, and marks the mission's own the
    // contract keeps by their task.
    private void CreateObjectives(Contract contract)
    {
        var types = _objectiveGroups.SelectMany(g => g.Objectives ?? []).Where(o => o != null && o.ObjectiveTypeData != null).ToList();
        var created = new List<MissionObjectiveData>();
        Added = created;
        var typeNames = types.GroupBy(o => o.name).ToDictionary(g => g.Key, g => g.First().ObjectiveTypeData.Name);
        var tasks = contract.Objectives.ToDictionary(o => o.Id, o => ObjectiveTasks.Of(o, id => typeNames.TryGetValue(id, out var name) ? name : null));
        foreach (var objective in contract.Objectives.Where(o => o.Spec != null))
            created.Add(ContractObjectives.Create(objective, tasks[objective.Id], Look(types, objective.Required)));
        foreach (var objective in contract.Objectives.Where(o => o.Spec == null))
        foreach (var data in types.Where(o => o.name == objective.Id).Distinct())
            Mark(data, tasks[objective.Id], objective.Required);
    }

    private void Mark(MissionObjectiveData objective, ObjectiveTask? task, bool required)
    {
        var type = objective.ObjectiveTypeData;
        var copy = Object.Instantiate(type);
        copy.name = type.name;
        ObjectiveMarks.Dress(copy, task, required);
        _marked.Add((objective, type));
        objective.ObjectiveTypeData = copy;
    }

    private static ObjectiveTypeData? Look(IReadOnlyList<MissionObjectiveData> objectives, bool required)
    {
        var type = required ? MissionObjectiveData.ObjectiveTypes.Main : MissionObjectiveData.ObjectiveTypes.Secondary;
        var look = objectives.Where(o => o.ObjectiveType == type).Concat(objectives).FirstOrDefault();
        return look == null ? null : look.ObjectiveTypeData;
    }

    /// <summary>The overridden values, for the log.</summary>
    public string Describe() =>
        $"difficulty {_mission.MissionDifficulty} (was {_difficulty}), spawn x{_mission.SpawnModifier:0.##} (was x{_spawnModifier:0.##}), " +
        $"points x{_mission.PointLimitModifier:0.##} (was x{_pointLimitModifier:0.##}), " +
        $"enemies {(_mission.EnemyTypeData == null ? "map's own" : _mission.EnemyTypeData.name)}, " +
        $"objective groups {string.Join(" | ", _mission.ObjectiveGroups.Select(g => string.Join(", ", g.Objectives.Select(o => o.name))))}";
}
