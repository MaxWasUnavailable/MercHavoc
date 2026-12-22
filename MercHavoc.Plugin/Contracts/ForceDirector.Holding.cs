using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Hunting and assaulting copies while escorted units stranded at a work objective wait for the player's unit
///     (<see cref="EscortGroup.AnyWaiting" />): each holds a post where its lead stood as it began to hold, as a guard
///     does, or, where that lies within <see cref="GuardPosts.StrandedRing" /> of stranded units, at the nearest spot clear
///     of them as guards' posts are (<see cref="GuardPosts.Holds" />). Its unit groups defend (<see cref="UnitGroupType.Defense" />), so their sector's attack command doesn't send
///     them to whatever the enemy spots, are assigned to the post and hear only alerts about what is at it
///     (<see cref="PostWatch" />); its vehicles' goals stay where they are. Once no stranded units wait, they attack again
///     and the hunt and assault steering moves them. A duel's squad holds the same way at its start (the hidden start
///     part).
/// </summary>
[RequiresMember(typeof(UnitGroup), nameof(UnitGroup.UnitGroupType))]
internal sealed partial class ForceDirector
{
    private sealed partial class Field
    {
        private readonly Dictionary<int, SectorPoint> _holds = new();

        // Keeps the copy on its hold post, made when it first holds where its lead stands, or at the nearest clear spot
        // when that is within the stranded ring (GuardPosts.Holds); its vehicles' goals stand round a post made elsewhere.
        private void HoldWhileWaiting(ForceCopy copy, Vector2 lead)
        {
            if (!_holds.TryGetValue(copy.Id, out var point) || point == null)
            {
                var stranded = Stranded();
                var at = HoldPost(lead, stranded);
                point = new GameObject($"MercHavoc force hold #{copy.Id}").AddComponent<SectorPoint>();
                point.transform.position = at;
                point.Radius = PostRadius;
                _holds[copy.Id] = point;
                if (at != lead)
                    GoalsRound(copy, at);
                _logger.Info($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' #{copy.Id} holds at ({at.x:0}, {at.y:0})" +
                             (at == lead ? "" : $", its lead at ({lead.x:0}, {lead.y:0})") +
                             (stranded.Count == 0 ? "" : $", {stranded.Min(s => Numerics.Vector2.Distance(ScenePlaces.ToVector(at), s)):0} from the nearest stranded unit"));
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

        // Where a copy whose lead stands at lead holds: the first of the spots GuardPosts.Holds gives that is the lead's or
        // clear on the ground, else where the lead stands.
        private Vector2 HoldPost(Vector2 lead, IReadOnlyCollection<Numerics.Vector2> stranded)
        {
            var spots = GuardPosts.Holds(ScenePlaces.ToVector(lead), FirstDefendPoints().Select(ScenePlaces.ToVector), PostGuarded(), stranded)
                .Select(ToUnity).ToList();
            if (spots.FirstOrDefault() == lead)
                return lead;
            if (spots.Where(s => GroundSpots.Clear(s, PostClearance)).Cast<Vector2?>().FirstOrDefault() is { } post)
                return post;
            Warn($"Force '{Force.Id}': no spot clear of the stranded units to hold at; holding where the lead stands");
            return lead;
        }

        // Has every holding copy attack again, once no stranded units wait.
        private void ReleaseHolds()
        {
            if (_holds.Count == 0)
                return;
            _logger.Info($"Force '{Force.Id}': {_holds.Count} holding squad(s) close in");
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
