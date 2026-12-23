using System;
using System.Collections.Generic;
using System.Linq;
using AI.Units;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.UI;
using Pathfinding;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The site of a contract (<see cref="Contract.Site" />) in its mission, on walkable ground of the map as it is played, and
///     the mission's escort brought to it (<see cref="ContractObjective.ToSite" />): the escort's path
///     (<see cref="EscortController._escortPoints" />) is led to the site (<see cref="EscortRoute" />), which its objective
///     marks as a place to go beside the escorted unit until it is decided.
/// </summary>
/// <remarks>
///     The controller reads its path in its <c>Start</c>, which comes with the objective's activation. The game's
///     <see cref="EscortTarget" /> completes once the last point is reached, and the unit stays on it
///     (<see cref="UnitEscorteeBehaviour" /> keeps it as its destination).
/// </remarks>
[Feature(ContractRun.FeatureName)]
[RequiresMember(typeof(EscortTarget), nameof(EscortTarget._controller))]
[RequiresMember(typeof(EscortController), nameof(EscortController._escortPoints))]
[RequiresMember(typeof(EscortController), nameof(EscortController._escorteeBehaviour))]
[RequiresMember(typeof(EscortController), nameof(EscortController._pointReachedDistance))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._selectedObjectiveTargets))]
[RequiresMember(typeof(PlayerExitHandler), nameof(PlayerExitHandler.FailMission))]
internal sealed class SceneSite(Contract contract, ILogger logger)
{
    // How far from the content's point the site may be put without a warning.
    private const float SnapTolerance = 5f;

    private MissionObjective? _objective;
    private EscortTarget? _escort;
    private MarkerTarget? _marker;
    private bool _failed;

    /// <summary>Where the site is, or null without one or before its mission scene is loaded.</summary>
    public Vector2? Position { get; private set; }

    private GameObject? Escorted => _escort != null && _escort.Target != null && _escort.Target.activeInHierarchy ? _escort.Target : null;

    /// <summary>
    ///     Finds the site on the map and leads the escort there, given the mission's <paramref name="objectives" /> in its
    ///     loaded scene, before their first <c>Start</c>.
    /// </summary>
    public void Prepare(IReadOnlyList<MissionObjective> objectives)
    {
        if (contract.Site is not { } site)
            return;
        if (MapBounds.Current is not { } map)
            throw new InvalidOperationException("The scene has no camera bounds.");
        var point = site.On(map, TurnedMap.IsTurned);
        var at = GroundSpots.OnGround(point);
        Position = at;
        logger.Info($"Contract '{contract.Name}': the site is at ({at.x:0}, {at.y:0})");
        if (Numerics.Vector2.Distance(point, ScenePlaces.ToVector(at)) > SnapTolerance)
            logger.Warn($"Contract '{contract.Name}': the site ({site.X:0}, {site.Y:0}) isn't on the map's ground and was moved");

        if (contract.Objectives.FirstOrDefault(o => o.ToSite) is not { } escort)
            return;
        var objective = objectives.FirstOrDefault(o => o.MissionObjectiveData.name == escort.Id);
        if (objective == null)
            throw new InvalidOperationException($"The mission has no objective '{escort.Id}'.");
        Lead(objective, at);
    }

    /// <summary>
    ///     Takes the site's marker away once the escort is decided, and fails the mission when the arrived unit is lost while a
    ///     required objective of a later stage waits to hold it (<see cref="ProtectTerms.Unit" />).
    /// </summary>
    public void Update()
    {
        if (_objective == null || _marker == null || _objective.State is not (MissionObjective.ObjectiveState.completed or MissionObjective.ObjectiveState.failed))
            return;
        if (!_marker.TargetCompleted)
        {
            _marker.TargetCompleted = true;
            logger.Info($"Contract '{contract.Name}': escort {Status()}");
        }

        if (_failed || ContractRun.Ending != null || _objective.State != MissionObjective.ObjectiveState.completed || Escorted != null || WaitingHold() is not { } hold)
            return;
        _failed = true;
        logger.Info($"Contract '{contract.Name}': the unit '{hold.Id}' holds was lost before its stage; the mission fails");
        HudNotices.Show(ProtectTarget.UnitLost(hold));
        try
        {
            PlayerExitHandler.FailMission();
        }
        catch (Exception e)
        {
            logger.Error("Could not fail the mission after the unit to hold was lost", e);
        }
    }

    /// <summary>The escort's state and how far it is from the site, for the debug channel.</summary>
    public string Status()
    {
        if (Position is not { } site)
            return "none";
        var escort = _objective == null ? "" : Escorted is not { } unit ? $", {_objective.State}, no unit" :
            $", {_objective.State}, unit at ({Of(unit).x:0}, {Of(unit).y:0}), {Vector2.Distance(Of(unit), site):0} from the site";
        return $"site ({site.x:0}, {site.y:0}){escort}";
    }

    // A required objective that is to hold the escorted unit and whose stage hasn't started.
    private ContractObjective? WaitingHold() =>
        contract.Objectives.FirstOrDefault(hold => hold.Required && hold.Spec?.Protect?.Unit == _objective!.MissionObjectiveData.name &&
                                                   ContractRun.Objectives().Any(o => o.MissionObjectiveData.name == hold.Id &&
                                                                                     o.State == MissionObjective.ObjectiveState.inactive));

    private void Lead(MissionObjective objective, Vector2 site)
    {
        var target = (objective._selectedObjectiveTargets ?? []).OfType<EscortTarget>().FirstOrDefault(t => t != null);
        var controller = target == null ? null : target._controller != null ? target._controller : target.GetComponentInChildren<EscortController>(true);
        if (target == null || controller == null)
            throw new InvalidOperationException($"Objective '{objective.MissionObjectiveData.name}' has no escort.");

        var escortee = controller._escorteeBehaviour != null ? controller._escorteeBehaviour : controller.GetComponentInChildren<UnitEscorteeBehaviour>(true);
        var start = escortee != null ? escortee.transform.position : target.Target.transform.position;
        var path = (controller._escortPoints ?? []).Where(p => p != null).ToList();
        var route = EscortRoute.To(ScenePlaces.ToVector(start), path.Select(p => ScenePlaces.ToVector(p.position)).ToList(), ScenePlaces.ToVector(site));

        var point = new GameObject("MercHavoc site").transform;
        point.SetParent(objective.transform, false);
        point.position = site;
        controller._escortPoints = [.. path.Take(route.Count - 1), point];
        _objective = objective;
        _escort = target;
        _marker = MarkerTarget.For(point.gameObject, objective.transform, new MarkLook(ObjectiveTask.Move, true));
        objective.Targets = [.. objective.Targets, _marker];
        ObjectiveMarks.Follow(objective);
        logger.Info($"Contract '{contract.Name}': escort '{objective.MissionObjectiveData.name}' drives from ({start.x:0}, {start.y:0}) by " +
                    string.Join(", ", route.Select(p => $"({p.X:0}, {p.Y:0})")));
        if (!InReach(target.Target, site, controller._pointReachedDistance))
            logger.Warn($"Contract '{contract.Name}': the site is out of reach of escort '{objective.MissionObjectiveData.name}', whose grid has no ground there");
    }

    // True when the unit's own grids have walkable ground within reach of the site, or the scene or the unit has none.
    private static bool InReach(GameObject? unit, Vector2 site, float reach)
    {
        var follower = unit == null ? null : unit.GetComponentInChildren<FollowerEntity>(true);
        if (follower == null || AstarPath.active == null)
            return true;
        var constraint = NearestNodeConstraint.Walkable;
        constraint.graphMask = follower.pathfindingSettings.graphMask;
        var nearest = AstarPath.active.GetNearest(site, constraint);
        return nearest.node != null && Vector2.Distance(nearest.position, site) <= reach;
    }

    private static Vector2 Of(GameObject unit)
    {
        var escortee = unit.GetComponentInChildren<UnitEscorteeBehaviour>(true);
        return escortee != null ? escortee.transform.position : unit.transform.position;
    }
}
