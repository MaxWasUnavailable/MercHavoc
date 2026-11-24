using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.UI;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The stages of a staged contract (<see cref="Contract.IsStaged" />) in its mission. Each is one of the objective groups
///     <see cref="MissionOverride" /> writes onto the mission, which the <see cref="MissionHandler" /> plays in order. A stage
///     after the first is announced as it starts (<see cref="ContractStages.Notices" />), and what the mission's own
///     objectives of later stages target stands from the start (<see cref="Stand" />).
/// </summary>
/// <remarks>
///     A <see cref="MissionObjective" /> switches its objects off in <c>Awake</c>, and while it is inactive in every
///     <c>Update</c> (<see cref="MissionObjective.EnableObjectiveObjects" />); the handler switches them on as it activates
///     the objective. A waiting objective has its objects switched on at the start and is itself disabled, so it doesn't
///     switch them off again, and enabled once the handler has activated it. Its targets, objects of their own, count what
///     is destroyed or collected meanwhile, so it completes as soon as it is active. It has no markers before: those come
///     with its activation (<c>ObjectiveTacMapMarker</c>). An elimination targets no object, and an escort's would set off
///     without its objective, so both wait as the game has them wait.
/// </remarks>
[Feature(ContractRun.FeatureName)]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._active))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._objGroupIndex))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._selectedObjectiveTargets))]
internal sealed class MissionStages(Contract contract, ILogger logger)
{
    private readonly List<MissionObjective> _waiting = [];
    private readonly int _last = contract.Objectives.Max(o => o.Stage);

    /// <summary>The stage being played, from 1; 0 before the mission is active, one more than the last stage after it.</summary>
    public int Current { get; private set; }

    /// <summary>
    ///     Puts what the mission's own objectives of later stages target on the map, given the mission's
    ///     <paramref name="objectives" /> in its loaded scene, before its handler starts.
    /// </summary>
    public void Stand(IEnumerable<MissionObjective> objectives)
    {
        var later = contract.Objectives.Where(o => o.Stage > 1 && o.Spec == null).Select(o => o.Id).ToHashSet();
        foreach (var objective in objectives.Where(o => later.Contains(o.MissionObjectiveData.name)))
        {
            var id = objective.MissionObjectiveData.name;
            var selected = (objective._selectedObjectiveTargets ?? []).Where(t => t != null).ToList();
            if (selected.Any(t => t is EliminationTarget))
                continue;
            if (selected.Count == 0 || selected.Any(t => t is EscortTarget) || !objective.gameObject.activeInHierarchy)
            {
                logger.Warn($"Contract '{contract.Name}': what objective '{id}' targets can't stand before its stage and appears with it");
                continue;
            }

            _waiting.Add(objective);
            objective.enabled = false;
            foreach (var shown in (objective._objectiveObjects ?? []).Where(o => o != null))
                shown.SetActive(true);
            foreach (var target in objective.Targets.Where(t => t != null))
                target.gameObject.SetActive(selected.Contains(target));
            logger.Info($"Contract '{contract.Name}': the {selected.Count} target(s) of later objective '{id}' stand from the start");
        }
    }

    /// <summary>
    ///     Follows the stage <paramref name="handler" /> plays: hands the waiting objectives it activated back to the game and
    ///     announces a stage that started, without what is already done of it. Returns the stage that started, or null.
    /// </summary>
    public int? Update(MissionHandler handler, IEnumerable<MissionObjective> objectives)
    {
        foreach (var objective in _waiting.Where(o => o == null || o.State != MissionObjective.ObjectiveState.inactive).ToList())
        {
            _waiting.Remove(objective);
            if (objective != null)
                objective.enabled = true;
        }

        var stage = handler._active ? Math.Min(handler._objGroupIndex, _last) + 1 : 0;
        if (stage <= Current)
            return null;
        Current = stage;
        if (stage > _last)
            return null;
        if (stage == 1)
            return stage;
        logger.Info($"Contract '{contract.Name}': stage {stage} of {_last} started");
        var done = objectives.Where(Done).Select(o => o.MissionObjectiveData.name).ToHashSet();
        var open = MissionTemplates.HudObjectives(contract).Where(o => !done.Contains(o.Id)).ToList();
        foreach (var notice in ContractStages.Notices(open, stage))
            HudNotices.Show(notice);
        return stage;
    }

    private static bool Done(MissionObjective objective) =>
        objective._selectedObjectiveTargets is { Count: > 0 } targets && targets.All(t => t != null && t.TargetCompleted);
}
