using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The objectives the game mode adds to a contract's mission (<see cref="ContractObjective.Spec" />), played through the
///     game's own objective flow, so the HUD, tac map, objective groups, extraction, mission completion and failure treat
///     them as the mission's own. Each is a runtime <c>MissionObjectiveData</c> named by the objective's id, with a copy of
///     one of the mission's <c>ObjectiveTypeData</c> named by the objective's HUD label (<see cref="Create" />), which
///     <see cref="MissionOverride" /> puts in the objective group of its stage. Once the mission scene is loaded, before
///     its <c>MissionHandler</c> starts, <see cref="Inject" /> adds a <c>MissionObjective</c> under the handler for each,
///     with a <see cref="ContractTarget" />, an object shown while the objective is active (a reach objective's place) and
///     a tac map marker. A required objective's <c>OnFailed</c> fails the mission (<c>PlayerExitHandler.FailMission</c>), as
///     the scenes wire their own.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._objectives))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._active))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(ObjectiveTacMapMarker), nameof(ObjectiveTacMapMarker._HudIndicatorPrefab))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.FailMission))]
internal static class ContractObjectives
{
    /// <summary>The self-check feature of the objectives the game mode adds.</summary>
    public const string FeatureName = "Contract objectives";

    /// <summary>True if the objectives the game mode adds can be played.</summary>
    public static bool Available => Features.IsEnabled(typeof(ContractObjectives));

    /// <summary>
    ///     The game's objective data for <paramref name="objective" />: Main when required, else Secondary, looking like
    ///     <paramref name="look" /> (colour, icons, radar marker) where given.
    /// </summary>
    public static MissionObjectiveData Create(ContractObjective objective, ObjectiveTypeData? look)
    {
        var type = look != null ? Object.Instantiate(look) : ScriptableObject.CreateInstance<ObjectiveTypeData>();
        type.name = objective.Id;
        type.Name = ObjectiveCheck.For(objective).Label;
        type.LocalizedNameString = new LocalizedString();
        var data = ScriptableObject.CreateInstance<MissionObjectiveData>();
        data.name = objective.Id;
        data.ObjectiveTypeData = type;
        data.ObjectiveType = objective.Required ? MissionObjectiveData.ObjectiveTypes.Main : MissionObjectiveData.ObjectiveTypes.Secondary;
        return data;
    }

    /// <summary>Destroys the objective data <see cref="Create" /> made.</summary>
    public static void Destroy(MissionObjectiveData data)
    {
        if (data.ObjectiveTypeData != null)
            Object.Destroy(data.ObjectiveTypeData);
        Object.Destroy(data);
    }

    /// <summary>
    ///     Adds the scene objectives of <paramref name="contract" />'s objectives the game mode adds, one per item of
    ///     <paramref name="data" />, to <paramref name="handler" />, which activates them with their objective group.
    /// </summary>
    /// <exception cref="InvalidOperationException">The handler has already started, so it wouldn't activate them.</exception>
    public static void Inject(MissionHandler handler, Contract contract, IReadOnlyList<MissionObjectiveData> data, ILogger logger)
    {
        if (handler._active)
            throw new InvalidOperationException($"Mission handler '{handler.name}' started before the objectives were added.");
        var indicator = Object.FindObjectsByType<ObjectiveTacMapMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Select(m => m._HudIndicatorPrefab)
            .FirstOrDefault(p => p != null);

        foreach (var objectiveData in data)
        {
            var objective = contract.Objectives.First(o => o.Id == objectiveData.name);
            handler._objectives.Add(Build(handler, contract, objective, objectiveData, indicator));
            logger.Info($"Contract '{contract.Name}': added objective '{objective.Id}' ({objective.Spec!.Kind}, " +
                        $"{(objective.Required ? "required" : "bonus")}) to mission handler '{handler.name}'");
        }
    }

    private static MissionObjective Build(MissionHandler handler, Contract contract, ContractObjective objective, MissionObjectiveData data,
        GameObject? indicator)
    {
        var root = new GameObject($"MercHavoc objective {objective.Id}");
        root.SetActive(false);
        root.transform.SetParent(handler.transform, false);
        var shown = new GameObject("Place");
        shown.transform.SetParent(root.transform, false);
        var targetObject = new GameObject("Target");
        targetObject.transform.SetParent(root.transform, false);

        var target = (ContractTarget)targetObject.AddComponent(ContractTarget.For(objective.Spec!.Kind));
        target.Setup(contract, objective, data.ObjectiveTypeData, shown);
        var missionObjective = root.AddComponent<MissionObjective>();
        missionObjective.MissionObjectiveData = data;
        missionObjective.Targets = [target];
        missionObjective._objectiveObjects = [shown];
        missionObjective.OnEnableObjective ??= new UnityEvent();
        missionObjective.OnCompletion ??= new UnityEvent();
        missionObjective.OnFailed ??= new UnityEvent();
        if (objective.Required)
            missionObjective.OnFailed.AddListener(PlayerExitHandler.FailMission);
        var marker = root.AddComponent<ObjectiveTacMapMarker>();
        marker._HudIndicatorPrefab = indicator;
        root.SetActive(true);
        // After the objective's Awake, which selects the targets it counts.
        missionObjective.Targets = [target, .. target.Markers];
        return missionObjective;
    }
}
