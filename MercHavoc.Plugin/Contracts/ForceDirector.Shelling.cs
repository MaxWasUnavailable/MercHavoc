using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using Numerics = System.Numerics;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     What comes round the contract's standing protect sites (<see cref="ForcePlacementKind.AroundSites" />): batteries that
///     shell them (<see cref="ForceOrder.Shell" />) and drop pods.
/// </summary>
/// <remarks>
///     <para>
///         A battery takes a clear spot at firing distance (<see cref="GunLine" />) joined to the sites, enters on it out of
///         the player's sight, or at the spawn point nearest it, and holds it as <see cref="ForceOrder.Hold" /> does. Each of
///         its living guns (<see cref="ForceSpawn.GunTag" />) drops a shell (<see cref="SiteShells" />) on one of the standing sites
///         whenever its <see cref="GunFire" /> is due, wherever it is. The protect objective marks the guns
///         (<see cref="ProtectTarget" />).
///     </para>
///     <para>
///         A pod lands beyond the turrets (<see cref="SitePods" />), nearest a direction at least a quarter of the circle round the
///         sites from where the assaulting squad before it entered, clear of the squad, the turrets, the batteries and the pods
///         still landing, and joined to the sites; without such a spot, on a spawn point.
///     </para>
/// </remarks>
internal sealed partial class ForceDirector
{
    /// <summary>The living guns of the force's batteries.</summary>
    public static IReadOnlyList<EnemyUnit> Guns() => _field?.Counted(ForceSpawn.GunTag) ?? [];

    private sealed partial class Field
    {
        private readonly Dictionary<int, GunFire> _guns = new();

        // Where a battery stands; null, with a warning, when the map has no such ground.
        private PostPlan? PlanBattery()
        {
            var sites = ProtectTarget.StandingSites().ToList();
            if (sites.Count == 0 || MapBounds.Current is not { } map)
                return null;
            var player = PlayerUnit.Position() is { } at ? ScenePlaces.ToVector(at) : ScenePlaces.ToVector(sites[0]);
            var ground = map.Grid(GroundStep, GroundMargin).OrderBy(_ => Random.value);
            var spot = GunLine.Spot(ground, sites.Select(ScenePlaces.ToVector).ToList(), player, Batteries().Select(ScenePlaces.ToVector).ToList(),
                g => GroundSpots.Clear(ToUnity(g), PostClearance), g => GroundSpots.Way(Closest(sites, ToUnity(g)), ToUnity(g)));
            if (spot is not { } post)
            {
                Warn($"Force '{Force.Id}': no clear ground for guns round the sites; they shell from their sector");
                return null;
            }

            var site = Closest(sites, ToUnity(post));
            _logger.Info($"Force '{Force.Id}': guns at ({post.X:0}, {post.Y:0}), {Vector2.Distance(site, ToUnity(post)):0} from the nearest site, " +
                         $"{GroundSpots.Way(site, ToUnity(post)):0} on foot");
            return new PostPlan(site, ToUnity(post));
        }

        // The posts of the batteries in the field.
        private IEnumerable<Vector2> Batteries() =>
            Roster.Alive.Where(c => c.Spawn.Order == ForceOrder.Shell && _posts.TryGetValue(c.Id, out var post) && post.Point != null)
                .Select(c => (Vector2)_posts[c.Id].Point.transform.position);

        private static Vector2 Closest(IEnumerable<Vector2> sites, Vector2 at) => sites.OrderBy(s => (s - at).sqrMagnitude).First();

        // Has every gun whose shell is due fire at a standing site.
        private void Shell(float now)
        {
            var guns = Counted(ForceSpawn.GunTag);
            if (guns.Count == 0)
                return;
            var sites = ProtectTarget.ShelledSites().ToList();
            foreach (var gun in guns)
            {
                if (!_guns.TryGetValue(gun.Id, out var fire))
                    _guns[gun.Id] = fire = new GunFire(now);
                if (sites.Count == 0 || !fire.Due(now))
                    continue;
                var site = sites[Random.Range(0, sites.Count)];
                SiteShells.Fall(site.Position, Mathf.RoundToInt(site.FullHealth * GunFire.SiteShare));
            }
        }

        // Where a pod comes down round the sites, on another side than the attackers that entered at last did, or null when no
        // spot there is clear.
        private Vector2? SpotAroundSites(PodStrike pods, float clearance, IReadOnlyList<Vector2> sites, Vector2? last)
        {
            if (sites.Count == 0)
                return null;
            var squad = AiVehicles.OnSide(UnitSide.Player).Where(v => !v.IsDestroyed).Select(v => v.Position).ToList();
            if (PlayerUnit.Position() is { } player)
                squad.Add(player);
            var guarded = sites.Select(ScenePlaces.ToVector).ToList();
            var spot = SitePods.Spot(guarded,
                SiteTurretDrop.Positions().Concat(Batteries()).Select(ScenePlaces.ToVector).ToList(), squad.Select(ScenePlaces.ToVector).ToList(),
                SitePods.Turn(guarded, last is { } entry ? ScenePlaces.ToVector(entry) : null, Random.value),
                at => Refusal(ToUnity(at)));
            return spot is { } found ? ToUnity(found) : null;

            string? Refusal(Vector2 at) =>
                _landing.Values.Any(l => Vector2.Distance(l.Spot, at) <= l.Clearance + clearance) ? "near a pod"
                : !pods.CanLand(at, clearance) ? "blocked"
                : !GroundSpots.Joined(at, sites[0]) ? "cut off"
                : null;
        }

        private IEnumerable<string> ShellingStatus()
        {
            var sites = ProtectTarget.StandingSites().ToList();
            return Counted(ForceSpawn.GunTag).Select(g => $"  gun '{g.Name}' at ({g.Position.x:0}, {g.Position.y:0})" +
                                                          (sites.Count == 0 ? "" : $", {sites.Min(s => Vector2.Distance(s, g.Position)):0} from the nearest site"));
        }
    }
}
