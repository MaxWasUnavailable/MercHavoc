using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Hunting and assaulting copies while escorted units stranded at a work objective wait for the player's unit
///     (<see cref="EscortGroup.AnyWaiting" />): each holds a post where its lead stood as it began to hold, as a guard
///     does. Its unit groups defend (<see cref="UnitGroupType.Defense" />), so their sector's attack command doesn't send
///     them to whatever the enemy spots, are assigned to the post and hear only alerts about what is at it
///     (<see cref="PostWatch" />); its vehicles' goals stay where they are. Once no stranded units wait, they attack again
///     and the hunt and assault steering moves them.
/// </summary>
[RequiresMember(typeof(UnitGroup), nameof(UnitGroup.UnitGroupType))]
internal sealed partial class ForceDirector
{
    private sealed partial class Field
    {
        private readonly Dictionary<int, SectorPoint> _holds = new();

        // Keeps the copy on its hold post, made where its lead stands when it first holds.
        private void HoldWhileWaiting(ForceCopy copy, Vector2 at)
        {
            if (!_holds.TryGetValue(copy.Id, out var point) || point == null)
            {
                point = new GameObject($"MercHavoc force hold #{copy.Id}").AddComponent<SectorPoint>();
                point.transform.position = at;
                point.Radius = PostRadius;
                _holds[copy.Id] = point;
                _logger.Info($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' #{copy.Id} holds at ({at.x:0}, {at.y:0}) while stranded units wait");
            }

            foreach (var group in _groups.TryGetValue(copy.Id, out var groups) ? groups.Where(Alive) : [])
            {
                if (!group.TryGetComponent<UnitGroup>(out var unitGroup))
                    continue;
                if (unitGroup.UnitGroupType != UnitGroupType.Defense)
                {
                    unitGroup.UnitGroupType = UnitGroupType.Defense;
                    PostWatch.Keep(group, point.transform);
                }

                if (unitGroup.AssignedSectorPoint != point)
                    unitGroup.AssignSectorPoint(point);
            }
        }

        // Has every holding copy attack again, once no stranded units wait.
        private void ReleaseHolds()
        {
            if (_holds.Count == 0)
                return;
            _logger.Info($"Force '{Force.Id}': {_holds.Count} squad(s) holding for stranded units close in");
            foreach (var id in _holds.Keys.ToList())
                ReleaseHold(id);
        }

        // Has the copy attack again if it holds: an assaulting copy that has a protect site to go for while stranded
        // units still wait.
        private void ReleaseHold(int id)
        {
            if (!_holds.Remove(id, out var point))
                return;
            foreach (var group in _groups.TryGetValue(id, out var groups) ? groups.Where(Alive) : [])
            {
                if (!group.TryGetComponent<UnitGroup>(out var unitGroup))
                    continue;
                unitGroup.UnitGroupType = UnitGroupType.Attack;
                PostWatch.Release(group);
            }

            if (point != null)
                Object.Destroy(point.gameObject);
        }

        // Removes every hold post, when the force stops being fielded.
        private void DropHolds()
        {
            foreach (var point in _holds.Values.Where(p => p != null))
                Object.Destroy(point.gameObject);
            _holds.Clear();
        }

        // The copy's lead: its first living unit, else its first vehicle; null when none is left.
        private Vector2? Lead(ForceCopy copy, IReadOnlyList<Unit> units)
        {
            if (units.Count > 0)
                return units[0]._unitPosition.transform.position;
            return Vehicles(copy).FirstOrDefault() is { } vehicle ? vehicle.Position : null;
        }

        // The copy's living units with a position.
        private List<Unit> UnitsOf(ForceCopy copy) =>
            (_groups.TryGetValue(copy.Id, out var groups) ? groups.Where(Alive) : [])
            .SelectMany(g => g.GetComponentsInChildren<Unit>())
            .Where(u => u._unitPosition != null)
            .ToList();
    }
}
