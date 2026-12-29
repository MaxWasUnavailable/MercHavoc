using System.Collections.Generic;
using System.Linq;
using AI.Commanding;
using MercHavoc.Allies;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The force's guards and patrols (<see cref="ForceOrder.Guard" />, <see cref="ForceOrder.Hold" />,
///     <see cref="ForceOrder.Patrol" />) at the contract's objectives (<see cref="ObjectiveSpots" />).
/// </summary>
/// <remarks>
///     <para>
///         The objectives' open spots are gathered into anchors (<see cref="GuardPosts.Anchors" />). A copy placed at the
///         objectives (<see cref="ForcePlacementKind.Objectives" />) takes a required anchor no copy holds, else the one the
///         fewest copies hold (<see cref="GuardPosts.Least" />), and a post on a clear spot of the band around it in
///         sight of it (<see cref="GuardPosts.Candidates" />, <see cref="GuardPosts.Post" />, <see cref="GroundSpots" />,
///         <see cref="SightLines.Reaches" />): it enters on its post when that is out of the
///         player's reach (<see cref="GuardPosts.CanEnter" />), else at the spawn point nearest the post, or by pod near
///         the post, clear of standing protect sites as the post is. Copies still coming down in pods count toward their
///         anchors. Without an anchor with a clear post it enters over the sectors. A holding copy placed at the site
///         (<see cref="ForcePlacementKind.Site" />) takes the site as its anchor. One that guards or holds one of the
///         contract's points (<see cref="ForcePlacementKind.Points" />) stands on it, or in the band round it when the
///         point isn't clear.
///     </para>
///     <para>
///         The start's guards at the objectives and its patrols come after its other squads. While required anchors with a
///         post are more than the guards, the patrols and then the guards are split into pickets that guard one each, with
///         one of their groups or more (<see cref="Pickets" />); a patrol no anchor needs stays one. Anchors at stranded
///         escorted units need none.
///     </para>
///     <para>
///         A guarding or patrolling copy holds a post: an object at the scene's root with a <see cref="SectorPoint" /> that
///         its unit groups are assigned to (<see cref="UnitGroup.AssignSectorPoint" />), which sends their units there and
///         keeps them about it as a sector's defend point does, and that its vehicles' goals stand around. A guard's post is
///         its placement's, else one at the anchor nearest where it entered. A patrol's post moves along its route
///         (<see cref="PatrolRoute" />) every two seconds: a post at each anchor (its placement's at that anchor), from the
///         one nearest where it entered; four posts round a lone anchor; the sectors' first defend points without one.
///         Posts keep their distance from stranded escorted units, fielded or to be fielded at a placed work spot
///         (<see cref="GuardPosts.StrandedClearance" />), and a patrol's way goes round them (<see cref="GuardPosts.StrandedWay" />). A patrol counts as engaged while the player's unit or a squadmate is within <see cref="PatrolRoute.EngageRange" />
///         of its units' centre. A group a sector assigns elsewhere (<see cref="AICommandSector.ReassignUnitGroup" />) is
///         assigned to its post again. A guard with no post holds its sector as a defending copy does, unless units are
///         stranded: then it guards the sectors' first defend point nearest where it entered that is clear of them
///         (<see cref="GuardPosts.Clear" />).
///     </para>
///     <para>
///         A holding copy is a guard that isn't called away: its unit groups hear only alerts about what is at their post
///         (<see cref="PostWatch" />), and its vehicles, which go for opponents within 150 units, hold where they stand
///         (<see cref="AiOrder.Hold" />) once they are at their goals, until they are hit.
///     </para>
///     <para>Each objective's completion is logged with how near the force's units were to its spots.</para>
/// </remarks>
[RequiresMember(typeof(UnitGroup), nameof(UnitGroup.AssignSectorPoint))]
[RequiresMember(typeof(UnitGroup), nameof(UnitGroup.AssignedSectorPoint))]
[RequiresMember(typeof(SectorPoint), nameof(SectorPoint.Radius))]
internal sealed partial class ForceDirector
{
    // The radius of a post, within which a group's units are sent.
    private const float PostRadius = 5f;

    // How far a post must have clear of the map's and the units' colliders.
    private const float PostClearance = 6f;

    // How far from its post a copy's groups spawn when it enters there, and how far apart its vehicles stand.
    private const float EntrySpread = 4f;
    private const float VehicleSpacing = 8f;

    // How near its goal a vehicle starts to hold. It drives up to about 12 from it, the distance vehicles follow at.
    private const float HoldArrival = 16f;

    // The posts round a lone anchor a patrol walks between.
    private const int LoopPosts = 4;

    private sealed partial class Field
    {
        private readonly Dictionary<int, CopyPost> _posts = new();
        private readonly Dictionary<AiVehicle, int> _hits = new();
        private readonly HashSet<string> _completed = [];

        // The anchor and post of the next copy of a spawn placed at the objectives, holding the site, guarding or holding a
        // point, or shelling the sites; null for another spawn, or when no anchor has a clear post.
        private PostPlan? PlanPost(ForceSpawn spawn)
        {
            if (spawn.Order == ForceOrder.Shell)
                return PlanBattery();
            if (AtPoint(spawn) is { } point)
                return point;
            List<GuardAnchor> anchors;
            if (spawn.At.Kind == ForcePlacementKind.Objectives)
                anchors = Anchors().ToList();
            else if (spawn is { Order: ForceOrder.Hold, At.Kind: ForcePlacementKind.Site } && ContractRun.Site is { } site)
                anchors = [new GuardAnchor([new GuardSpot("site", ToVector(site), true)])];
            else
                return null;
            var guarded = PostGuarded();
            var stranded = Stranded();
            while (anchors.Count > 0)
            {
                var pick = GuardPosts.Least(anchors, anchors.Select(Load).ToList());
                if (PostAt(anchors[pick], guarded, stranded) is { } post)
                    return new PostPlan(ToUnity(anchors[pick].Position), post);
                anchors.RemoveAt(pick);
            }

            Warn($"Force '{Force.Id}': {(spawn.At.Kind == ForcePlacementKind.Site ? "the site has no clear post" : "no objective has a clear post; spawning over the sectors")}");
            return null;
        }

        // The post of a copy that guards or holds a point: the point itself, or the nearest clear spot in the band round it.
        private static PostPlan? AtPoint(ForceSpawn spawn)
        {
            if (spawn is not { Order: ForceOrder.Guard or ForceOrder.Hold, At.Kind: ForcePlacementKind.Points or ForcePlacementKind.Point } ||
                ContractRun.Point(spawn.At) is not { } point)
                return null;
            if (GroundSpots.Clear(point, PostClearance))
                return new PostPlan(point, point);
            return PostAt(new GuardAnchor([new GuardSpot("point", ToVector(point), true)]), PostGuarded(), Stranded()) is { } post ? new PostPlan(point, post) : null;
        }

        // The copies that hold a post at an anchor or are coming down to one.
        private int Load(GuardAnchor anchor) =>
            _posts.Values.Select(p => p.Anchor).Concat(_landing.Values.Select(l => l.Anchor))
                .Count(at => at is { } place && Vector2.Distance(place, ToUnity(anchor.Position)) < GuardPosts.Inner);

        // The start's guards and then its patrols to spawn, those split into pickets that the required anchors without a copy need.
        private IReadOnlyList<ForceCopy> WithPickets(IReadOnlyList<ForceCopy> guards, IReadOnlyList<ForceCopy> patrols)
        {
            if (guards.Count + patrols.Count == 0)
                return [];
            var guarded = PostGuarded();
            var stranded = Stranded();
            var empty = Anchors().Count(a => a.Required && Load(a) == 0 && !GuardPosts.IsStranded(a.Position, stranded) && PostAt(a, guarded, stranded) != null);
            var taken = Pickets.Share(guards.Select(Size).ToList(), patrols.Select(Size).ToList(), empty);
            return guards.SelectMany((g, i) => taken.Guards[i] <= 1 ? [g] : Split(g, taken.Guards[i]))
                .Concat(patrols.SelectMany((p, i) => taken.Patrols[i] == 0 ? [p] : Split(p, taken.Patrols[i]))).ToList();

            int Size(ForceCopy copy) => copy.Spawn.Groups.Count;
            IReadOnlyList<ForceCopy> Split(ForceCopy copy, int parts) => Roster.Split(copy, Pickets.Split(copy.Spawn, parts));
        }

        private static IReadOnlyList<GuardAnchor> Anchors() =>
            GuardPosts.Anchors(ObjectiveSpots.All().Select(s => new GuardSpot(s.Objective, ToVector(s.Position), s.Required)).ToList());

        // The post round an anchor, from a random turn, with a line to what it watches where a clear spot has one; null when
        // no spot is clear. Round stranded units, which guards keep away from, any clear spot does.
        private static Vector2? PostAt(GuardAnchor anchor, IReadOnlyCollection<Numerics.Vector2> guarded, IReadOnlyCollection<Numerics.Vector2> stranded) =>
            PostAt(anchor.Position, GuardPosts.IsStranded(anchor.Position, stranded) ? [] : anchor.Watched, guarded, stranded, Random.value);

        private static Vector2? PostAt(Numerics.Vector2 centre, IReadOnlyCollection<Numerics.Vector2> watched, IReadOnlyCollection<Numerics.Vector2> guarded,
            IReadOnlyCollection<Numerics.Vector2> stranded, float turn)
        {
            var post = GuardPosts.Post(GuardPosts.Candidates(centre, turn, guarded, stranded), watched,
                (from, spot) => PostLines(ToUnity(from), ToUnity(spot)), spot => GroundSpots.Clear(ToUnity(spot), PostClearance));
            return post is { } at ? ToUnity(at) : null;
        }

        // How many lines a post's units have to a spot: from the post and the ground about it they stand on, up to five.
        private static int PostLines(Vector2 post, Vector2 spot) =>
            new[] { Vector2.zero, Vector2.up, Vector2.down, Vector2.left, Vector2.right }.Count(side => SightLines.Reaches(post + side * VehicleSpacing, spot));

        // The places posts keep the site distance from: standing protect sites and escorted units on their way that aren't
        // stranded. Stranded ones keep the stranded clearance instead (Stranded).
        private static IReadOnlyCollection<Numerics.Vector2> PostGuarded() =>
            ProtectTarget.StandingSites(stranded: false).Select(ScenePlaces.ToVector).ToList();

        // Where escorted units are stranded: those fielded, and the work spots of those still to be fielded.
        private static IReadOnlyCollection<Numerics.Vector2> Stranded() =>
            EscortGroup.Stranded().Concat(EscortedTarget.StrandedSpots()).Select(ScenePlaces.ToVector).ToList();

        // Gives a guarding or patrolling copy its post once its groups have entered at entered.
        private void Post(ForceCopy copy, Vector2 entered, PostPlan? plan)
        {
            var order = copy.Spawn.Order;
            if (order is not (ForceOrder.Guard or ForceOrder.Hold or ForceOrder.Shell or ForceOrder.Patrol))
                return;
            RemovePost(copy.Id);
            var guarded = PostGuarded();
            var stranded = Stranded();
            var anchor = plan?.Anchor;
            PatrolRoute? route = null;
            Vector2? post = plan?.Post;
            if (order != ForceOrder.Patrol && plan == null && Anchors().OrderBy(a => Vector2.Distance(ToUnity(a.Position), entered)).FirstOrDefault() is { } nearest)
            {
                anchor = ToUnity(nearest.Position);
                post = PostAt(nearest, guarded, stranded);
            }
            else if (order == ForceOrder.Patrol && PatrolPosts(plan, guarded, stranded) is { Count: > 0 } posts)
            {
                route = PatrolRoute.Through(posts.Select(ScenePlaces.ToVector).ToList(), ScenePlaces.ToVector(entered), stranded);
                post = ToUnity(route.Current);
            }

            if (post == null && order != ForceOrder.Patrol && stranded.Count > 0)
            {
                anchor = null;
                post = ClearDefendPoints(guarded, stranded).OrderBy(p => Vector2.Distance(p, entered)).Cast<Vector2?>().FirstOrDefault();
            }

            if (post is not { } at)
            {
                Warn($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' has no post to {(order == ForceOrder.Patrol ? "patrol" : "guard")}; it holds its sector");
                return;
            }

            var point = new GameObject($"MercHavoc force post #{copy.Id}").AddComponent<SectorPoint>();
            point.transform.position = at;
            point.Radius = PostRadius;
            _posts[copy.Id] = new CopyPost(point, anchor, route);
            Hold(copy, _posts[copy.Id]);
            if (StaysPut(order))
                foreach (var group in _groups[copy.Id].Where(Alive))
                    PostWatch.Keep(group, point.transform);
            _logger.Info($"Force '{Force.Id}': squad '{copy.Spawn.Squad}' #{copy.Id} " +
                         (route == null ? $"{(StaysPut(order) ? "holds" : "guards")} ({at.x:0}, {at.y:0})" : $"patrols {route.Points.Count} post(s) from ({at.x:0}, {at.y:0})") +
                         (anchor is { } place ? $", {Vector2.Distance(at, place):0} from the objective place ({place.x:0}, {place.y:0})" : "") +
                         $", {Vector2.Distance(at, entered):0} from where it entered" +
                         (stranded.Count == 0 ? "" : $", {(route?.Points ?? [ScenePlaces.ToVector(at)]).Min(p => stranded.Min(s => Numerics.Vector2.Distance(p, s))):0} from the nearest stranded unit"));
        }

        // A patrol's posts: one at each anchor, the placement's at its own; posts round a lone anchor; the sectors' clear
        // first defend points without one, or while units are stranded and no anchor has a clear post.
        private List<Vector2> PatrolPosts(PostPlan? plan, IReadOnlyCollection<Numerics.Vector2> guarded, IReadOnlyCollection<Numerics.Vector2> stranded)
        {
            var anchors = Anchors();
            var defendPoints = ClearDefendPoints(guarded, stranded).Select(p => (Vector2?)p);
            IEnumerable<Vector2?> posts = anchors.Count switch
            {
                0 => defendPoints,
                1 => Enumerable.Range(0, LoopPosts).Select(i => PostAt(anchors[0].Position, [], guarded, stranded, (float)i / LoopPosts)),
                _ => anchors.Select(a => plan is { } own && Vector2.Distance(own.Anchor, ToUnity(a.Position)) < GuardPosts.Inner ? own.Post : PostAt(a, guarded, stranded))
            };
            var distinct = Distinct(posts);
            return distinct.Count == 0 && anchors.Count > 0 && stranded.Count > 0 ? Distinct(defendPoints) : distinct;
        }

        // The posts without those within two post radii of one before them.
        private static List<Vector2> Distinct(IEnumerable<Vector2?> posts)
        {
            var distinct = new List<Vector2>();
            foreach (var post in posts)
                if (post is { } at && distinct.All(d => Vector2.Distance(d, at) >= PostRadius * 2))
                    distinct.Add(at);
            return distinct;
        }

        // The sectors' first defend points clear for a post (GuardPosts.Clear).
        private static IEnumerable<Vector2> ClearDefendPoints(IReadOnlyCollection<Numerics.Vector2> guarded, IReadOnlyCollection<Numerics.Vector2> stranded) =>
            GuardPosts.Clear(FirstDefendPoints().Select(ScenePlaces.ToVector), guarded, stranded).Select(ToUnity);

        private static IEnumerable<Vector2> FirstDefendPoints()
        {
            var command = Object.FindAnyObjectByType<AICommand>();
            return command == null ? [] : command._sectors.Where(s => s != null).SelectMany(s => DefendPoints(s).Take(1)).Select(ToUnity);
        }

        // Moves the patrols' posts along their routes and keeps every guarding and patrolling copy on its post.
        private void HoldPosts()
        {
            foreach (var id in _posts.Keys.ToList())
            {
                var copy = Roster.Alive.FirstOrDefault(c => c.Id == id);
                if (copy == null || !_groups.ContainsKey(id))
                {
                    RemovePost(id);
                    continue;
                }

                var post = _posts[id];
                if (post.Point == null)
                {
                    RemovePost(id);
                    continue;
                }

                var moved = false;
                if (post.Route is { } route && Centre(id) is { } centre)
                {
                    var next = ToUnity(route.Step(ScenePlaces.ToVector(centre), Time.timeSinceLevelLoad, Engaged(centre)));
                    moved = next != (Vector2)post.Point.transform.position;
                    post.Point.transform.position = next;
                }

                Hold(copy, post, moved);
            }
        }

        // Assigns the copy's groups to its post where a sector moved them, and all of them once the post has moved, and
        // stands its vehicles' goals round it. A group whose point moves more than 10 units from where it was assigned
        // sends its units to new spots every frame (UnitGroup.UpdateGroupPositions) until it is assigned again.
        private void Hold(ForceCopy copy, CopyPost post, bool moved = false)
        {
            foreach (var group in _groups.TryGetValue(copy.Id, out var groups) ? groups.Where(Alive) : [])
                if (group.TryGetComponent<UnitGroup>(out var unitGroup) && (moved || unitGroup.AssignedSectorPoint != post.Point))
                    unitGroup.AssignSectorPoint(post.Point);
            GoalsRound(copy, post.Point.transform.position);
            if (!StaysPut(copy.Spawn.Order))
                return;
            var guns = copy.Spawn.Order == ForceOrder.Shell ? Counted(ForceSpawn.GunTag).Select(g => g.Vehicle).ToList() : [];
            foreach (var vehicle in Vehicles(copy))
                if (_goals.TryGetValue(vehicle, out var goal) && goal != null)
                    HoldAt(vehicle, goal.position, guns.Contains(vehicle));
        }

        // True for the orders whose copies aren't called away from their post.
        private static bool StaysPut(ForceOrder order) => order is ForceOrder.Hold or ForceOrder.Shell;

        // Stands the goals of the copy's vehicles round at, the first on it.
        private void GoalsRound(ForceCopy copy, Vector2 at)
        {
            var slot = 0;
            foreach (var vehicle in Vehicles(copy))
                if (_goals.TryGetValue(vehicle, out var goal) && goal != null)
                    goal.position = at + (slot++ == 0 ? Vector2.zero : (Vector2)(Quaternion.Euler(0f, 0f, 60f * slot) * Vector2.right * VehicleSpacing));
        }

        // Has a vehicle hold where it stands once it is at its goal, until it is hit; one that stays drives there and holds
        // whatever it sees or takes.
        private void HoldAt(AiVehicle vehicle, Vector2 goal, bool stays)
        {
            var hit = _hits.TryGetValue(vehicle, out var hits) && vehicle.HitsTaken > hits;
            _hits[vehicle] = vehicle.HitsTaken;
            var order = hit && !stays ? AiOrder.Engage
                : Vector2.Distance(vehicle.Position, goal) <= HoldArrival ? AiOrder.Hold
                : stays ? AiOrder.Follow
                : vehicle.Order;
            if (order != vehicle.Order)
                vehicle.Command(order);
        }

        // The centre of the copy's living units; null when none is left.
        private Vector2? Centre(int copy)
        {
            var units = _groups[copy].Where(Alive).SelectMany(EnemyUnits.In).Select(u => u.Position).ToList();
            return units.Count == 0 ? null : units.Aggregate(Vector2.zero, (sum, p) => sum + p) / units.Count;
        }

        // True while the player's unit or a squadmate is within the engage range of at.
        private static bool Engaged(Vector2 at) =>
            PlayerUnit.Position() is { } player && Vector2.Distance(player, at) <= PatrolRoute.EngageRange ||
            AiVehicles.OnSide(UnitSide.Player).Any(v => !v.IsDestroyed && Vector2.Distance(v.Position, at) <= PatrolRoute.EngageRange);

        private void RemovePost(int copy)
        {
            if (!_posts.TryGetValue(copy, out var post))
                return;
            if (post.Point != null)
                Object.Destroy(post.Point.gameObject);
            _posts.Remove(copy);
        }

        // Removes every post, when the force stops being fielded.
        private void DropPosts()
        {
            foreach (var copy in _posts.Keys.ToList())
                RemovePost(copy);
        }

        private IEnumerable<string> PostStatus() =>
            _posts.Where(p => _groups.ContainsKey(p.Key) && p.Value.Point != null).Select(p =>
            {
                Vector2 at = p.Value.Point.transform.position;
                var from = Centre(p.Key) is { } centre ? $"{Vector2.Distance(centre, at):0}" : "?";
                var what = p.Value.Route is { } route ? $"patrolling post {route.Index + 1}/{route.Points.Count}" : "guarding";
                return $"  #{p.Key} {what} at ({at.x:0}, {at.y:0}): units {from} from it" +
                       (p.Value.Anchor is { } anchor ? $", post {Vector2.Distance(at, anchor):0} from its objective place" : "");
            });

        // Logs the objectives completed since the last tick with the force's units near their spots.
        private void LogCompletions(IReadOnlyList<ObjectiveStatus> objectives)
        {
            foreach (var objective in objectives)
                if (objective.Progress == ObjectiveProgress.Completed && _completed.Add(objective.Id))
                    _logger.Info($"Force '{Force.Id}': objective '{objective.Id}' completed; {ObjectiveSpots.Describe(objective.Id)}");
        }
    }

    // Where a copy placed at the objectives goes: the anchor it takes and its post there.
    private sealed class PostPlan(Vector2 anchor, Vector2 post)
    {
        public Vector2 Anchor { get; } = anchor;
        public Vector2 Post { get; } = post;
    }

    // A guarding or patrolling copy's post, the anchor it guards (none for a patrol through the sectors), and a patrol's route.
    private sealed class CopyPost(SectorPoint point, Vector2? anchor, PatrolRoute? route)
    {
        public SectorPoint Point { get; } = point;
        public Vector2? Anchor { get; } = anchor;
        public PatrolRoute? Route { get; } = route;
    }
}
