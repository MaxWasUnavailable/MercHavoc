using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The force's entry by drop pod (<see cref="ForceEntry.Pod" />).
/// </summary>
/// <remarks>
///     A copy that enters by pod has one of the game's support pod strikes (<see cref="PodStrike" />) come down for it as
///     the squad's drop does (<see cref="PodDrop" />), scaled to its largest unit. Near an objective, the extraction or the
///     player's unit, ahead of it, or the copy's post at the objectives (the posts part), the pod lands on the first spot of <see cref="PodLanding" /> that is walkable and clear
///     (<see cref="PodStrike.CanLand" />) and away from the pods still landing, in the player's view; for the other placements, or without such a spot, it
///     lands on the placement's spawn point. Once the pod has opened, the copy's groups are spawned on its spot and handed
///     to the spawn point's sector as any other copy's. Until then the copy is landing: it isn't destroyed, and
///     <see cref="Ongoing" /> lists it. Without a loaded pod strike, or with the drop entry feature disabled, the copy
///     enters by the ground.
/// </remarks>
internal sealed partial class ForceDirector
{
    // How far from the pod's spot a group spawns, as a spawn point spreads its groups.
    private const float LandingSpread = 1f;

    private sealed partial class Field
    {
        private readonly Dictionary<int, PodLandingSite> _landing = new();
        private bool _startTargetsUnchecked;

        // The copies coming down in pods, for Ongoing and the status.
        public IEnumerable<string> Landings() => _landing.Select(l => $"force drop pod '{l.Value.Squad}' #{l.Key}");

        private bool Landing(int copy) => _landing.ContainsKey(copy);

        // Checks the start's targets now, or once its pods have landed.
        private void CheckStartTargetsOnceLanded()
        {
            _startTargetsUnchecked = _landing.Count > 0;
            if (!_startTargetsUnchecked)
                CheckStartTargets();
        }

        // Drops the copy's groups in a pod near the site's placement; returns the number of groups it carries, or null when
        // no pod can come down, so the copy enters by the ground.
        private int? DropCopy(ForceCopy copy, Site site, PostPlan? post)
        {
            if (!Features.IsEnabled(typeof(PodStrike)))
            {
                Warn($"Force '{Force.Id}': feature '{SquadDrop.FeatureName}' is disabled; drop pod spawns enter by the ground");
                return null;
            }

            var pods = PodStrike.Find();
            if (pods == null)
            {
                Warn($"Force '{Force.Id}': no support pod strike is loaded; drop pod spawns enter by the ground");
                return null;
            }

            var prefabs = copy.Spawn.Groups.Select(Prefab).Where(p => p != null).ToList();
            if (prefabs.Count == 0)
                return null;

            var size = PodStrike.CargoSize(prefabs.Select(p => p!));
            var clearance = pods.Clearance(DropPlan.PodScale(size, pods.PodSize()), size);
            var spot = copy.Spawn.At.Kind == ForcePlacementKind.AroundSites && SpotAroundSites(pods, clearance, ProtectTarget.StandingSites().ToList(), _lastAssault) is { } around
                ? around
                : LandingSpot(post?.Post ?? Anchor(copy.Spawn.At), copy.Spawn.At, site, pods, clearance,
                    post == null ? [] : Guarded());
            var plan = pods.Plan;
            NoteAssault(copy, spot);
            _landing[copy.Id] = new PodLandingSite(copy.Spawn.Squad, spot, clearance, CopyUnits(copy), post?.Anchor);
            try
            {
                PodDrop.Begin(SceneManager.GetSceneByName(scene), spot, size, pods, 0f, plan.InPodSeconds, () => Landed(copy, site, spot, post), _logger);
            }
            catch
            {
                _landing.Remove(copy.Id);
                throw;
            }

            var player = PlayerUnit.Position();
            _logger.Info($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' #{copy.Id} drops by pod '{pods.Pod.name}' (size {size:0.#}) at ({spot.x:0}, {spot.y:0})" +
                         (player is { } position ? $", {Vector2.Distance(spot, position):0} units from the player's unit" : "") +
                         $"; out in {plan.InPodSeconds:0.0}s");
            return prefabs.Count;
        }

        // The first walkable, clear spot near the place (the placement's, or the copy's post), away from the pods still
        // landing and at least SpawnSites.MinSiteDistance from the guarded places, else the site's spawn point.
        private Vector2 LandingSpot(Vector3? near, ForcePlacement at, Site site, PodStrike pods, float clearance,
            IReadOnlyCollection<System.Numerics.Vector2> guarded)
        {
            Vector2 point = site.Point.transform.position;
            if (near is not { } anchor)
                return point;

            var playerPosition = PlayerUnit.Position() is { } player ? ToVector(player) : new System.Numerics.Vector2(float.MaxValue, float.MaxValue);
            foreach (var spot in PodLanding.Candidates(ToVector(anchor), playerPosition, Random.value))
            {
                var candidate = new Vector2(spot.X, spot.Y);
                if (_landing.Values.All(l => Vector2.Distance(l.Spot, candidate) > l.Clearance + clearance) &&
                    guarded.All(g => System.Numerics.Vector2.Distance(spot, g) >= SpawnSites.MinSiteDistance) && pods.CanLand(candidate, clearance))
                    return candidate;
            }

            Warn($"Force '{Force.Id}': no clear spot for a drop pod near {at.Kind}; it lands on {site.Name}'s spawn point");
            return point;
        }

        // Spawns the copy's groups on the pod's spot once it has opened, while its contract still runs.
        private void Landed(ForceCopy copy, Site site, Vector2 spot, PostPlan? post)
        {
            _landing.Remove(copy.Id);
            if (_field != this || !ContractRun.Playing)
                return;
            Enter(copy, site, (prefab, _) => Object.Instantiate(prefab, spot + Random.insideUnitCircle * LandingSpread, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f))),
                spot, post);
            if (_startTargetsUnchecked && _landing.Count == 0)
            {
                _startTargetsUnchecked = false;
                CheckStartTargets();
            }
        }
    }

    // A pod coming down: the squad it carries and its units, where it lands, the radius it needs clear and the objective
    // anchor of the post it carries its squad to, if any.
    private sealed class PodLandingSite(string squad, Vector2 spot, float clearance, int units, Vector2? anchor)
    {
        public Vector2? Anchor { get; } = anchor;
        public string Squad { get; } = squad;
        public Vector2 Spot { get; } = spot;
        public float Clearance { get; } = clearance;
        public int Units { get; } = units;
    }
}
