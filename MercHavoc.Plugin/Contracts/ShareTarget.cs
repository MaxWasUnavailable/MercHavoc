using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The share of one of the mission's own objectives a contract requires (<see cref="ObjectiveShare" />). It takes the place
///     of the objective's selected targets, the pieces, as the one target the game checks: an <c>EliminationTarget</c>, whose
///     <c>Progress</c> and <c>Quota</c> <c>MissionObjective.CountObjectiveProgress</c> shows as the HUD counter. The game
///     completes the objective once the share is done and fails it once too few pieces are left. The pieces stay in the
///     objective's <c>Targets</c>, so those beyond the share keep their markers, can still be collected or destroyed after it is
///     completed, and count for the contract's rest objective (<see cref="RestTarget" />).
/// </summary>
/// <remarks>
///     As the handler activates an objective, <c>MissionObjective.EnableObjectiveObjects</c> switches the targets that aren't
///     selected off and then raises <c>OnEnableObjective</c>, which is when the pieces are replaced. An objective without
///     objects of its own raises nothing and switches nothing, so its pieces are replaced at once.
/// </remarks>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._selectedObjectiveTargets))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective.OnEnableObjective))]
internal sealed class ShareTarget : EliminationTarget
{
    private readonly HashSet<int> _done = [];
    private List<ObjectiveTarget> _pieces = [];
    private ObjectiveShare _share = null!;

    /// <summary>The pieces of the objective, those done included.</summary>
    public IReadOnlyList<ObjectiveTarget> Pieces => _pieces;

    /// <summary>Puts the shares of <paramref name="contract" /> on the mission's <paramref name="objectives" />, before its handler starts.</summary>
    public static void Prepare(Contract contract, IEnumerable<MissionObjective> objectives, ILogger logger)
    {
        var shares = contract.Objectives.Where(o => o.Share != null).ToDictionary(o => o.Id, o => o.Share!);
        foreach (var objective in objectives.Where(o => shares.ContainsKey(o.MissionObjectiveData.name)))
        {
            var share = shares[objective.MissionObjectiveData.name];
            if (objective._objectiveObjects is { Length: > 0 })
                objective.OnEnableObjective.AddListener(() => Take(objective, share, logger));
            else
                Take(objective, share, logger);
        }
    }

    /// <summary>The targets <paramref name="objective" /> counts: the pieces of one with a share, else those selected.</summary>
    public static IReadOnlyList<ObjectiveTarget> Counted(MissionObjective objective)
    {
        var selected = objective._selectedObjectiveTargets ?? [];
        return selected.OfType<ShareTarget>().FirstOrDefault()?.Pieces ?? selected;
    }

    /// <summary>The share of the running contract's objective <paramref name="id" />, or null before the objective is active.</summary>
    public static ShareTarget? Of(string id) =>
        ContractRun.Objectives().Where(o => o.MissionObjectiveData.name == id)
            .SelectMany(o => o._selectedObjectiveTargets ?? []).OfType<ShareTarget>().FirstOrDefault(t => t != null);

    /// <summary>The pieces done and lost so far. A piece that is gone or switched off before it was done is lost.</summary>
    public PieceTally Tally()
    {
        var lost = 0;
        for (var i = 0; i < _pieces.Count; i++)
        {
            var piece = _pieces[i];
            if (piece != null && piece.TargetCompleted)
                _done.Add(i);
            else if (!_done.Contains(i) && (piece == null || piece.TargetFailed || !piece.gameObject.activeInHierarchy))
                lost++;
        }

        return new PieceTally(_pieces.Count, _done.Count, lost);
    }

    /// <summary>Completes pieces for testing: those still missing from the share, or <paramref name="all" /> of them.</summary>
    public void Complete(bool all)
    {
        var missing = all ? _pieces.Count : _share.Need - Tally().Done;
        foreach (var piece in _pieces.Where(p => p != null && !p.TargetCompleted).Take(missing))
            piece.OnTargetComplete();
    }

    /// <inheritdoc />
    public override void CheckTarget()
    {
        if (TargetFailed)
            return;
        var tally = Tally();
        Progress = _share.Progress(tally);
        switch (_share.State(tally))
        {
            case ObjectiveCheckState.Completed:
                OnTargetComplete();
                break;
            case ObjectiveCheckState.Failed:
                MercHavocPlugin.Log.Info($"{name}: {tally.Lost} of {tally.Total} pieces lost, too many for the {_share.Need} needed");
                OnTargetFailed();
                break;
        }
    }

    // Replace EliminationTarget's, which count the game's elimination score.
    private new void OnEnable()
    {
    }

    private new void OnDisable()
    {
    }

    private static void Take(MissionObjective objective, ObjectiveShare share, ILogger logger)
    {
        var id = objective.MissionObjectiveData.name;
        var pieces = Counted(objective).ToList();
        if (objective._selectedObjectiveTargets.OfType<ShareTarget>().Any())
            return;
        if (pieces.Count != share.Count)
            logger.Warn($"Objective '{id}' has {pieces.Count} piece(s) in the mission, not the {share.Count} of its contract");

        var host = new GameObject($"MercHavoc share of {id}");
        host.transform.SetParent(objective.transform, false);
        var target = host.AddComponent<ShareTarget>();
        target._pieces = pieces;
        target._share = share with { Need = Mathf.Min(share.Need, pieces.Count) };
        target.Quota = target._share.Need;
        objective._selectedObjectiveTargets = [target];
        logger.Info($"Objective '{id}' needs {target.Quota} of its {pieces.Count} piece(s)");
    }
}
