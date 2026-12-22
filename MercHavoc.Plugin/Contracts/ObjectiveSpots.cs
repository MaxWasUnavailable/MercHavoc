using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Where the running contract's objectives are in the loaded scene, which the force's guards and patrols hold
///     (<see cref="GuardPosts" />), and how near the force's units are to them (<see cref="ObjectiveContest" />). An
///     objective's spots are its selected targets' (<see cref="MissionObjective._selectedObjectiveTargets" />):
///     each one's <see cref="ObjectiveTarget.Target" />, else the target itself; a reach, recover or work objective's are its
///     places once placed, and that of an escort brought to the contract's site (<see cref="SceneSite" />) is the site.
///     Elimination, survive and destroy objectives have none (what they count moves or is everywhere), nor do protect
///     objectives, whose sites the force keeps clear of.
/// </summary>
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._selectedObjectiveTargets))]
[RequiresMember(typeof(MissionObjective), nameof(MissionObjective._objectiveObjects))]
internal static class ObjectiveSpots
{
    /// <summary>
    ///     The spots of the running contract's objectives in the scene; with <paramref name="open" /> only those of
    ///     objectives not yet completed or failed, without their completed targets.
    /// </summary>
    public static IReadOnlyList<ObjectiveSpot> All(bool open = true)
    {
        var required = ContractRun.Contract?.Objectives.Where(o => o.Spec?.Protect == null).ToDictionary(o => o.Id, o => o.Required) ?? [];
        return ContractRun.Objectives()
            .Where(o => required.ContainsKey(o.MissionObjectiveData.name))
            .Where(o => !open || o.State is MissionObjective.ObjectiveState.inactive or MissionObjective.ObjectiveState.active)
            .SelectMany(o => Spots(o, required[o.MissionObjectiveData.name], open))
            .ToList();
    }

    /// <summary>
    ///     The running contract's objective spots with the distance to the force's nearest unit and the units within
    ///     <see cref="ObjectiveContest.Radius" />, and how many spots and objectives are contested, and required spots
    ///     guarded: with a unit within the radius that has a line to them.
    /// </summary>
    public static string Report()
    {
        var spots = All(false);
        if (spots.Count == 0)
            return "No objective of the running contract has a place";
        var units = ForceDirector.Units().Select(u => ScenePlaces.ToVector(u.Position)).ToList();
        var lines = spots.Select(s => $"{s.Objective} ({s.State}{(s.Required ? ", required" : "")}) at ({s.Position.x:0}, {s.Position.y:0}): {Describe(s, units)}").ToList();
        var open = spots.Where(s => s.State is MissionObjective.ObjectiveState.inactive or MissionObjective.ObjectiveState.active).ToList();
        var objectives = open.GroupBy(s => s.Objective).ToList();
        var required = open.Where(s => s.Required).ToList();
        lines.Insert(0, $"{units.Count} force unit(s) alive; open spots contested {open.Count(s => Contest(s, units).Contested)}/{open.Count}, " +
                        $"open objectives {objectives.Count(g => g.Any(s => Contest(s, units).Contested))}/{objectives.Count} (within {ObjectiveContest.Radius:0}), " +
                        $"required spots guarded {required.Count(s => InSight(s, units) > 0)}/{required.Count}");
        return string.Join("\n", lines);
    }

    /// <summary>How near the force's living units are to the spots of objective <paramref name="id" />, for the log.</summary>
    public static string Describe(string id)
    {
        var spots = All(false).Where(s => s.Objective == id).ToList();
        if (spots.Count == 0)
            return "no place";
        var units = ForceDirector.Units().Select(u => ScenePlaces.ToVector(u.Position)).ToList();
        return string.Join("; ", spots.Select(s => Describe(s, units)));
    }

    private static ObjectiveContest Contest(ObjectiveSpot spot, IEnumerable<System.Numerics.Vector2> units) =>
        ObjectiveContest.Of(ScenePlaces.ToVector(spot.Position), units);

    // How many of the units are within the contest radius of the spot with a line to it.
    private static int InSight(ObjectiveSpot spot, IEnumerable<System.Numerics.Vector2> units) =>
        units.Select(u => new Vector2(u.X, u.Y)).Count(u => Vector2.Distance(u, spot.Position) <= ObjectiveContest.Radius && SightLines.Reaches(u, spot.Position));

    private static string Describe(ObjectiveSpot spot, IReadOnlyCollection<System.Numerics.Vector2> units)
    {
        var contest = Contest(spot, units);
        return contest.Nearest is { } nearest
            ? $"nearest force unit {nearest:0}, {contest.Within} within {ObjectiveContest.Radius:0}, {InSight(spot, units)} of them in sight of it"
            : "no force unit";
    }

    private static IEnumerable<ObjectiveSpot> Spots(MissionObjective objective, bool required, bool open)
    {
        var id = objective.MissionObjectiveData.name;
        var targets = (objective._selectedObjectiveTargets is { Count: > 0 } selected ? selected : (IEnumerable<ObjectiveTarget>)(objective.Targets ?? []))
            .Where(t => t != null && !(open && t.TargetCompleted));
        foreach (var target in targets)
        {
            switch (target)
            {
                case PlacedTarget placed:
                    foreach (var spot in placed.IsPlaced ? placed.Spots : [])
                        yield return new ObjectiveSpot(id, objective.State, spot, required);
                    break;
                case ContractTarget or EliminationTarget:
                    break;
                case EscortTarget when ContractRun.EscortSite is { } site && ContractRun.Contract!.Objectives.Any(o => o.Id == id && o.ToSite):
                    yield return new ObjectiveSpot(id, objective.State, site, required);
                    break;
                default:
                    yield return new ObjectiveSpot(id, objective.State, target.Target != null ? target.Target.transform.position : target.transform.position,
                        required && target is not EscortTarget);
                    break;
            }
        }
    }
}

/// <summary>A spot of a contract objective in the scene.</summary>
internal sealed class ObjectiveSpot(string objective, MissionObjective.ObjectiveState state, Vector2 position, bool required)
{
    /// <summary>The objective's id.</summary>
    public string Objective { get; } = objective;

    /// <summary>The objective's state.</summary>
    public MissionObjective.ObjectiveState State { get; } = state;

    /// <summary>Where the spot is.</summary>
    public Vector2 Position { get; } = position;

    /// <summary>True for a spot of a required objective, but where an escorted unit on its way is: it doesn't stay there.</summary>
    public bool Required { get; } = required;
}
