using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Squads;
using Units.ComponentSystem;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Reads the running contract's mission as it stands: the contract's objectives by <see cref="MissionObjective.State" />, the
///     objective group from <see cref="MissionHandler._objGroupIndex" /> (the contract's own groups, which
///     <see cref="MissionOverride" /> wrote onto the mission), the extraction open while
///     <see cref="MissionHandler._exitObject" /> is active (also while a group's temporary extraction runs), the player's unit
///     (<see cref="PlayerUnit" />) and its <see cref="HealthHandler" />, every living enemy unit (<see cref="EnemyUnits" />), the
///     deployed squadmates and the cargoes picked up (<see cref="RecoverTarget.Carried" />). Classes using it declare the members below too.
/// </summary>
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._objGroupIndex))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._active))]
[RequiresMember(typeof(MissionHandler), nameof(MissionHandler._exitObject))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._currentHealth))]
[RequiresMember(typeof(HealthHandler), nameof(HealthHandler._maxHealth))]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._onDeathInvoked))]
internal static class MissionWatch
{
    /// <summary>The pooled health of the player's unit, or null while none is spawned.</summary>
    public static HealthHandler? Health()
    {
        var bridge = Object.FindAnyObjectByType<PlayerHealthHandler>();
        var health = bridge == null ? null : bridge.GetComponent<HealthHandler>();
        return health == null ? null : health;
    }

    /// <summary>The mission of <paramref name="contract" /> now, without its force.</summary>
    public static MissionSnapshot Snapshot(Contract contract)
    {
        var handler = ContractRun.Handler();
        var player = PlayerUnit.Position();
        var exit = handler == null ? null : handler._exitObject;
        var open = exit != null && exit.activeInHierarchy;
        var health = Health();
        var squadmates = SquadDeployment.Deployed.Select(d => d.Ally).ToList();
        return new MissionSnapshot
        {
            Time = Time.timeSinceLevelLoad,
            Objectives = Objectives(contract),
            Group = handler != null && handler._active ? handler._objGroupIndex + 1 : 0,
            ExtractionAvailable = open,
            ExtractionDistance = open && player is { } position ? Vector2.Distance(position, exit!.transform.position) : null,
            Enemies = EnemyUnits.Living().Count(),
            HealthPercent = health == null || health._maxHealth <= 0 ? null : health._currentHealth * 100.0 / health._maxHealth,
            SquadmatesLost = squadmates.Count(a => a.IsDestroyed),
            SquadmatesAlive = squadmates.Count(a => !a.IsDestroyed && !a.IsStoodDown)
        };
    }

    // The contract's objectives found in the scene: failed if any of an id's objectives failed, completed once all are.
    private static List<ObjectiveStatus> Objectives(Contract contract)
    {
        var scene = ContractRun.Objectives().GroupBy(o => o.MissionObjectiveData.name).ToDictionary(g => g.Key, g => g.ToList());
        return contract.Objectives.Where(o => scene.ContainsKey(o.Id)).Select(o =>
            new ObjectiveStatus(o.Id, o.Required, Progress(scene[o.Id].Select(s => s.State).ToList()))
            {
                PickedUp = o.Spec?.Kind == ObjectiveKind.Recover ? scene[o.Id].SelectMany(s => s.Targets ?? []).OfType<RecoverTarget>().Any(t => t.Carried) : null
            }).ToList();
    }

    private static ObjectiveProgress Progress(IReadOnlyList<MissionObjective.ObjectiveState> states)
    {
        if (states.Contains(MissionObjective.ObjectiveState.failed))
            return ObjectiveProgress.Failed;
        if (states.All(s => s == MissionObjective.ObjectiveState.completed))
            return ObjectiveProgress.Completed;
        return states.Contains(MissionObjective.ObjectiveState.active) ? ObjectiveProgress.Active : ObjectiveProgress.Inactive;
    }
}
