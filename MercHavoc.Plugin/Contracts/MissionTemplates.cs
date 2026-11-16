using System.Collections.Generic;
using System.Linq;
using DataManager;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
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
    /// <summary>The game's mission with asset name <paramref name="name" />, or null if missions aren't loaded or there is none.</summary>
    public static MissionData? Find(string name)
    {
        var manager = Object.FindAnyObjectByType<MissionDataManager>();
        return manager == null ? null : manager._missionData.Missions.FirstOrDefault(m => m != null && m.name == name);
    }

    /// <summary>True once the game's missions are loaded.</summary>
    public static bool Loaded => Object.FindAnyObjectByType<MissionDataManager>() != null;

    /// <summary>The enemy type asset named <paramref name="name" />, or null.</summary>
    public static EnemyTypeData? FindEnemyType(string name) =>
        Resources.FindObjectsOfTypeAll<EnemyTypeData>().FirstOrDefault(e => e.name == name);

    /// <summary>The problems of <paramref name="template" /> against the game's missions and enemy types.</summary>
    public static IReadOnlyList<string> Problems(ContractTemplate template, ContractContent content)
    {
        var mission = Find(template.Mission);
        if (mission == null)
            return [$"mission '{template.Mission}' not found"];

        var problems = template.Objectives.SelectMany(o => ObjectiveProblems(mission, o.Id, o.Required)).ToList();
        problems.AddRange(template.Targets
            .Where(t => t != template.Native)
            .Select(content.Faction)
            .Where(f => f?.EnemyType != null && FindEnemyType(f.EnemyType) == null)
            .Select(f => $"enemy type '{f!.EnemyType}' not found"));
        return problems;
    }

    /// <summary>The problems of <paramref name="contract" /> against the game's missions and enemy types.</summary>
    public static IReadOnlyList<string> Problems(Contract contract)
    {
        var mission = Find(contract.Mission);
        if (mission == null)
            return [$"mission '{contract.Mission}' not found"];

        var problems = contract.Objectives.SelectMany(o => ObjectiveProblems(mission, o.Id, o.Required)).ToList();
        if (contract.Enemies.EnemyType is { } enemyType && FindEnemyType(enemyType) == null)
            problems.Add($"enemy type '{enemyType}' not found");
        return problems;
    }

    /// <summary>
    ///     The objective list of <paramref name="contract" /> as the mission HUD names them (the objective type's
    ///     localized name, else its <c>Name</c>), with duplicates merged. An objective the game doesn't have keeps the
    ///     contract's own label.
    /// </summary>
    public static IReadOnlyList<ObjectiveLine> ObjectiveLines(Contract contract) => ObjectiveSummary.Lines(HudObjectives(contract));

    /// <summary>
    ///     The objectives of <paramref name="contract" />, each labelled as the mission HUD names it, unless that leaves
    ///     objectives with different contract labels named alike (<see cref="ObjectiveLabels.AsOnTheHud" />); an
    ///     objective the game doesn't have keeps the contract's own label.
    /// </summary>
    public static IReadOnlyList<ContractObjective> HudObjectives(Contract contract)
    {
        var mission = Find(contract.Mission);
        var data = mission?.GetMissionObjectives().Where(o => o != null).ToList() ?? [];
        return ObjectiveLabels.AsOnTheHud(contract.Objectives, id => HudName(data.FirstOrDefault(d => d.name == id)));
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

    private static IEnumerable<string> ObjectiveProblems(MissionData mission, string id, bool required)
    {
        var objective = mission.GetMissionObjectives().FirstOrDefault(o => o != null && o.name == id);
        if (objective == null)
            yield return $"objective '{id}' not found in mission '{mission.name}'";
        else if ((objective.ObjectiveType == MissionObjectiveData.ObjectiveTypes.Main) != required)
            yield return $"objective '{id}' is a {objective.ObjectiveType} objective; the template has it as {(required ? "required" : "a bonus")}";
    }
}

/// <summary>
///     A contract's terms written onto its template mission's <c>MissionData</c>: difficulty, spawn and point limit
///     modifiers, enemy type, and the objective groups narrowed to the contract's objectives (empty groups dropped).
///     The objective groups are replaced with new lists rather than edited, and <see cref="Restore" /> puts every
///     overridden value back.
/// </summary>
internal sealed class MissionOverride
{
    private readonly MissionData _mission;
    private readonly int _difficulty;
    private readonly float _spawnModifier;
    private readonly float _pointLimitModifier;
    private readonly EnemyTypeData _enemyType;
    private readonly List<MissionData.ObjectivesGroup> _objectiveGroups;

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
    ///     the mission's own, so missions tuned up by the game stay tuned up.
    /// </summary>
    public static MissionOverride Apply(MissionData mission, Contract contract, EnemyTypeData? enemyType)
    {
        var applied = new MissionOverride(mission);
        var objectives = contract.Objectives.Select(o => o.Id).ToHashSet();
        mission.MissionDifficulty = contract.Difficulty;
        mission.SpawnModifier = applied._spawnModifier * (float)contract.Enemies.SpawnModifier;
        mission.PointLimitModifier = applied._pointLimitModifier * (float)contract.Enemies.PointLimitModifier;
        if (enemyType != null)
            mission.EnemyTypeData = enemyType;
        mission.ObjectiveGroups = applied._objectiveGroups
            .Select(group => new MissionData.ObjectivesGroup
            {
                AllowTemporaryExtraction = group.AllowTemporaryExtraction,
                Objectives = (group.Objectives ?? []).Where(o => o != null && objectives.Contains(o.name)).ToList()
            })
            .Where(group => group.Objectives.Count > 0)
            .ToList();
        return applied;
    }

    /// <summary>Puts the mission's own values back.</summary>
    public void Restore()
    {
        _mission.MissionDifficulty = _difficulty;
        _mission.SpawnModifier = _spawnModifier;
        _mission.PointLimitModifier = _pointLimitModifier;
        _mission.EnemyTypeData = _enemyType;
        _mission.ObjectiveGroups = _objectiveGroups;
    }

    /// <summary>The overridden values, for the log.</summary>
    public string Describe() =>
        $"difficulty {_mission.MissionDifficulty} (was {_difficulty}), spawn x{_mission.SpawnModifier:0.##} (was x{_spawnModifier:0.##}), " +
        $"points x{_mission.PointLimitModifier:0.##} (was x{_pointLimitModifier:0.##}), " +
        $"enemies {(_mission.EnemyTypeData == null ? "map's own" : _mission.EnemyTypeData.name)}, " +
        $"objective groups {string.Join(" | ", _mission.ObjectiveGroups.Select(g => string.Join(", ", g.Objectives.Select(o => o.name))))}";
}
