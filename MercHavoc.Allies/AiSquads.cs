using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     A squad: the player-side AI vehicles following one vehicle, what they read from their leader's movement
///     (<see cref="SquadLead" />), the way they face (<see cref="SquadFront" />), the place each member keeps in the
///     squad's arc or file (<see cref="SquadSlots" />), given to the members still in the fight by least travel, where the
///     engaging members stand (<see cref="EngageSpot" />), and the places of its rear block (<see cref="AiVehicle.Rear" />,
///     Common's <see cref="SquadRear" />), given to the following vehicles of the block by least travel as well
///     (<see cref="RearSlots" />).
/// </summary>
internal sealed class AiSquad
{
    // How often the engaging members' spots are checked, in seconds.
    private const float LayInterval = 0.5f;

    // The player's fire cone either side of its aim, in degrees, and the room beyond the members' reach kept from it.
    private const float FireCone = 10f;
    private const float FireMargin = 2f;

    // The engaging members by how they stand: closing in, in line and standing off.
    private static readonly Footing[] Footings = [Footing.Ordered, Footing.Line, Footing.StandOff];

    private readonly Transform _leader;
    private readonly List<EngagingGroup> _groups;
    private readonly List<(int Id, Numerics.Vector2 Position)> _places = [];
    private readonly List<(int Id, Numerics.Vector2 Position)> _filing = [];
    private readonly List<(int Id, Numerics.Vector2 Position)> _rearPlaces = [];
    private readonly List<Numerics.Vector2> _kept = [];
    private readonly List<RearVehicle> _rearVehicles = [];
    private readonly RearBlock _block = new();
    private readonly SquadSlots _file = new();
    private readonly Func<int, bool, Numerics.Vector2> _place;
    private readonly Func<int, bool, Numerics.Vector2> _filePlace;
    private readonly Func<int, bool, Numerics.Vector2> _rearPlace;
    private Numerics.Vector2 _placeLeader;
    private float _placeDistance;
    private Numerics.Vector2 _rearHeading;
    private float _rearDepth;
    private float _arcRadius;
    private EngagingGroup? _nearest;
    private readonly FacedOpponent<Collider2D> _faced = new();
    private readonly List<(Collider2D Opponent, float Distance)> _seen = [];
    private readonly SquadEyes _eyes = new();
    private readonly KnownOpponents<Collider2D> _known = new(Fights);
    private readonly List<(Collider2D Opponent, Numerics.Vector2 At)> _sighted = [];
    private float _nextLook;
    private float _nextLay;
    private int _frame = -1;

    public AiSquad(Transform leader, List<AiVehicle> members)
    {
        _leader = leader;
        _place = (place, files) => files
            ? SquadFormation.Column(_placeLeader, FileHeading, place, _placeDistance, Reach)
            : SquadFormation.Slot(_placeLeader, Front.Facing, place, _placeDistance);
        _filePlace = (place, _) => _place(place, true);
        _rearPlace = (place, files) => SquadRear.Place(_placeLeader, _rearHeading, place, _rearPlaces.Count, _rearDepth, RearSpacing, files);
        Members = members;
        _groups = Footings.Select(footing => new EngagingGroup(footing)).ToList();
        var position = (Vector2)leader.position;
        Lead = new SquadLead(AiSquads.Numeric(position), AiSquads.Numeric(InitialHeading(position, members)));
        Front = new SquadFront(AiSquads.Numeric(position), Lead.Heading);
    }

    /// <summary>The leader's movement, observed once a frame.</summary>
    public SquadLead Lead { get; }

    /// <summary>The way the members' formation faces: toward an opponent they see, else the way the leader heads.</summary>
    public SquadFront Front { get; }

    /// <summary>The slot of the arc each member keeps, or would while it files.</summary>
    public SquadSlots Slots { get; } = new();

    /// <summary>The members in spawn order, gathered once a frame.</summary>
    public List<AiVehicle> Members { get; }

    /// <summary>The members still in the fight, gathered once a frame.</summary>
    public List<AiVehicle> Active { get; } = [];

    /// <summary>The widest reach of a member still in the fight, gathered once a frame.</summary>
    public float Reach { get; private set; }

    /// <summary>The vehicles of the rear block still in the fight that act on Follow, gathered once a frame.</summary>
    public List<AiVehicle> Rear { get; } = [];

    /// <summary>The places the rear block keeps, and whether it files.</summary>
    public SquadSlots RearSlots { get; } = new();

    /// <summary>The rear block's mean follow distance.</summary>
    public float RearDistance { get; private set; }

    /// <summary>How far apart the rear block's places are (Common's <see cref="SquadRear.Spacing" />).</summary>
    public float RearSpacing { get; private set; }

    /// <summary>The opponent the engaging members stand round; null while none engages.</summary>
    public Vector2? Threat => _nearest?.Threat;

    /// <summary>The player's fire lane while members engage; null otherwise.</summary>
    public FireLane? Lane { get; private set; }

    // The file lies behind the leader's track, and on the far side of the leader from an opponent the formation faces.
    private Numerics.Vector2 FileHeading => _faced.Current == null ? Lead.Heading : Front.Facing;

    /// <summary>
    ///     Where the member <paramref name="index" /> files behind the leader: at its place among the members that file, given to
    ///     them by least travel, or behind them all when it doesn't file yet.
    /// </summary>
    public Vector2 FilePlace(int index) =>
        AiSquads.Unity(_place(Files(index) ? _file.PlaceOf(index) : _filing.Count, true));

    private bool Files(int index)
    {
        foreach (var member in _filing)
            if (member.Id == index)
                return true;
        return false;
    }

    /// <summary>The leader's line of fire to the opponent the formation faces; null while it faces none.</summary>
    public FireLane? LineOfFire
    {
        get
        {
            var faced = _faced.Current;
            return faced == null ? null : new FireLane(_placeLeader, AiSquads.Numeric(faced.bounds.center), Reach + FireMargin, FireCone);
        }
    }

    /// <summary>
    ///     Where <paramref name="member" /> stands while it engages: its spot in the arc of the members that stand as it does
    ///     (<see cref="EngagingGroup" />); null without one.
    /// </summary>
    public Vector2? EngageSpot(AiVehicle member)
    {
        foreach (var group in _groups)
            if (group.Positions.TryGet(member.Index, out var spot))
                return AiSquads.Unity(spot);
        return null;
    }

    /// <summary>The place <paramref name="place" /> of the rear block, in its file when <paramref name="files" />.</summary>
    public Vector2 RearPlace(int place, bool files) => AiSquads.Unity(_rearPlace(place, files));

    /// <summary>Where the vehicle <paramref name="index" /> of the rear block goes (Common's <see cref="RearBlock" />).</summary>
    public RearGoal RearGoal(int index) => _block.GoalOf(index);

    /// <summary>
    ///     Whom the vehicle of the rear block at <paramref name="place" /> follows while its place is out of reach, and how
    ///     far behind: the vehicle of the block with the place before its own, else the leader at the block's depth.
    /// </summary>
    public (Vector2 At, float Distance) Ahead(int place)
    {
        if (place > 0)
            foreach (var vehicle in Rear)
                if (RearSlots.PlaceOf(vehicle.Index) == place - 1)
                    return (vehicle.Position, RearSpacing);
        return ((Vector2)_leader.position, _rearDepth);
    }

    /// <summary>
    ///     The opponent the squad knows of (Common's <see cref="KnownOpponents{T}" />) that it last saw nearest to
    ///     <paramref name="point" />, within <paramref name="radius" />, the one of <paramref name="mark" /> before any other, and
    ///     where that was, null while the squad has it in sight. No opponent for none.
    /// </summary>
    public (Collider2D? Opponent, Vector2? SeenAt) Known(Vector2 point, float radius, MarkedOpponent? mark)
    {
        var opponent = _known.Nearest(AiSquads.Numeric(point), radius, mark == null ? null : mark.IsAt);
        return opponent == null || _known.Sees(opponent) || _known.At(opponent) is not { } at
            ? (opponent, null)
            : (opponent, AiSquads.Unity(at));
    }

    /// <summary>The hitboxes of the opponents the squad knows of and where it last saw them.</summary>
    public IEnumerable<(Collider2D Opponent, Numerics.Vector2 At)> KnownOpponents() => _known.All;

    /// <summary>
    ///     Gathers the members and the rear block, observes the leader and gives the members still in the fight and the
    ///     following vehicles of the rear block their places, once a frame; the places are laid out at the members' mean
    ///     follow distance, and the rear block's at its own.
    /// </summary>
    public void Refresh()
    {
        if (_frame == Time.frameCount)
            return;
        _frame = Time.frameCount;
        AiSquads.Following(_leader, Members);
        Active.Clear();
        Rear.Clear();
        _places.Clear();
        _filing.Clear();
        _rearPlaces.Clear();
        Reach = 0f;
        var distance = 0f;
        foreach (var member in Members)
        {
            if (member.IsDestroyed || member.IsStoodDown)
                continue;
            if (member.Rear)
            {
                if (member.ActingOn != AiOrder.Follow)
                    continue;
                Rear.Add(member);
                _rearPlaces.Add((member.Index, AiSquads.Numeric(member.Position)));
                continue;
            }

            Active.Add(member);
            _places.Add((member.Index, AiSquads.Numeric(member.Position)));
            if (member.SquadSpotKept == PlaceKept.File)
                _filing.Add((member.Index, AiSquads.Numeric(member.Position)));
            distance += member.Tuning.FollowDistance;
            Reach = Mathf.Max(Reach, member.Reach);
        }

        var leader = AiSquads.Numeric(_leader.position);
        Lead.Observe(leader, Time.time);
        _placeLeader = leader;
        var faced = Faced();
        Front.Face(Time.time, leader, faced == null ? null : AiSquads.Numeric(faced.bounds.center), Lead.IsMoving);
        if (Active.Count > 0)
        {
            Look();
            distance /= Active.Count;
            _placeDistance = distance;
            var room = Room(distance, Active);
            Slots.Assign(Time.time, _places, Front.Facing, leader, room, _place);
            if (_filing.Count > 0)
                _file.Assign(Time.time, _filing, FileHeading, leader, room, _filePlace);
            if (Time.time >= _nextLay)
            {
                _nextLay = Time.time + LayInterval;
                LayEngaging(distance);
            }
        }
        else if (_nearest != null || AnyLaid())
        {
            foreach (var group in _groups)
                group.Clear();
            _nearest = null;
            Lane = null;
        }

        if (Rear.Count > 0)
            LayRear();
    }

    // Takes note of the opponents the squad has in sight, those the members fire on included.
    private void Look()
    {
        if (Time.time < _nextLook)
            return;
        _nextLook = Time.time + SquadEyes.LookInterval;
        _eyes.Open(_leader);
        _eyes.Opponents(_sighted);
        foreach (var member in Active)
            if (member.IsEngaged)
                _sighted.Add((member.EngageTarget!, AiSquads.Numeric(member.TargetAt)));
        _known.Observe(Time.time, _sighted, _eyes.Sees);
    }

    private static bool Fights(Collider2D opponent) =>
        opponent != null && opponent.isActiveAndEnabled && opponent.gameObject.layer == UnitSide.Player.OpposingLayer() &&
        !AiVehicles.IsUnnoticed(opponent.gameObject);

    // The opponent the formation faces, of those the members fire on (Common's FacedOpponent).
    private Collider2D? Faced()
    {
        var leader = (Vector2)_leader.position;
        _seen.Clear();
        foreach (var member in Active)
            if (member.IsEngaged && member.EngageTarget is { } target)
                _seen.Add((target, ((Vector2)target.bounds.center - leader).magnitude));
        return Choose(_faced, _seen);
    }

    /// <summary>
    ///     The opponent <paramref name="kept" /> chooses among the <paramref name="seen" /> ones and their distances from the
    ///     leader, once it has forgotten one that is out of the fight.
    /// </summary>
    public static Collider2D? Choose(FacedOpponent<Collider2D> kept, List<(Collider2D Opponent, float Distance)> seen)
    {
        if (kept.Current == null || !kept.Current.isActiveAndEnabled)
            kept.Forget();
        return kept.Choose(Time.time, seen);
    }

    // True while a group has places in its arc. Runs every frame, so without an enumerator.
    private bool AnyLaid()
    {
        for (var i = 0; i < _groups.Count; i++)
            if (_groups[i].Positions.Count > 0)
                return true;
        return false;
    }

    // Lays the rear block out behind the places of the members that keep them, away from the threat and beyond the
    // engaging arc while members engage, and files it while a member files; then lays where each vehicle of the block goes.
    private void LayRear()
    {
        var distance = 0f;
        var reach = 0f;
        foreach (var vehicle in Rear)
        {
            distance += vehicle.Tuning.FollowDistance;
            reach = Mathf.Max(reach, vehicle.Reach);
        }

        RearDistance = distance / Rear.Count;
        RearSpacing = SquadRear.Spacing(RearDistance, reach);
        Numerics.Vector2? threat = Threat is { } at ? AiSquads.Numeric(at) : null;
        _rearHeading = SquadRear.Heading(Lead.Heading, _placeLeader, threat);
        _kept.Clear();
        foreach (var member in Active)
            if (KeepsPlace(member) && Slots.PlaceOf(member.Index) is var place and >= 0)
                _kept.Add(member.SquadSpotKept == PlaceKept.File ? AiSquads.Numeric(FilePlace(member.Index)) : _place(place, false));
        var gap = SquadRear.Gap(RearSpacing, Reach, reach);
        _rearDepth = SquadRear.Depth(_placeLeader, _rearHeading, _kept, RearDistance, gap);
        if (threat is { } from)
            _rearDepth = Mathf.Max(_rearDepth, SquadRear.BeyondArc(Numerics.Vector2.Distance(_placeLeader, from), _arcRadius, gap));
        if (_filing.Count > 0)
            RearSlots.Narrow(Time.time);
        RearSlots.Assign(Time.time, _rearPlaces, _rearHeading, _placeLeader, Room(RearDistance, Rear), _rearPlace);

        _rearVehicles.Clear();
        foreach (var vehicle in Rear)
            _rearVehicles.Add(new RearVehicle(vehicle.Index, AiSquads.Numeric(vehicle.Position),
                _rearPlace(Mathf.Max(0, RearSlots.PlaceOf(vehicle.Index)), RearSlots.Files), vehicle.Reach));
        var lead = new RearLeader(_placeLeader, Lead.Heading, !Lead.IsStill(Time.time), LeaderRoom(reach));
        _block.Lay(_rearVehicles, lead, threat, Lane, RearSpacing, AiVehicle.ResumeDistance);
    }

    // A member that follows keeps its place: on Follow, or on Engage with no opponent to close in on.
    private static bool KeepsPlace(AiVehicle member) =>
        member.ActingOn == AiOrder.Follow || member.ActingOn == AiOrder.Engage && member.EngageTarget == null && member.Mark == null;

    // Lays an arc for the engaging members of each footing, those on a Focus Fire or Flank order apart, each round an opponent
    // of its own (EngagingGroup.Threat) and clear of the arcs before it. The squad's threat is the nearest of those opponents,
    // its arc's radius the widest, and its fire lane goes out past the furthest. A member that attacks without a place on the
    // flank for a while (Common's Placeless) goes on as on Engage.
    private void LayEngaging(float followDistance)
    {
        var leader = (Vector2)_leader.position;
        GroupMarking();
        _nearest = null;
        _arcRadius = 0f;
        var (furthest, reach) = (leader, 0f);
        foreach (var group in _groups)
        {
            group.Gather(Active, leader);
            if (group.Threat is not { } threat)
                continue;
            var distance = (threat - leader).sqrMagnitude;
            if (_nearest?.Threat is not { } nearest || distance < (nearest - leader).sqrMagnitude)
                _nearest = group;
            if (distance > (furthest - leader).sqrMagnitude)
                furthest = threat;
            reach = Mathf.Max(reach, group.Reach);
        }

        Lane = _nearest == null ? null : FireLane(leader, furthest, reach);
        for (var i = 0; i < _groups.Count; i++)
        {
            var group = _groups[i];
            if (group.Threat is not { } threat)
            {
                group.Clear();
                continue;
            }

            var lane = FireLane(leader, threat, group.Reach);
            _arcRadius = Mathf.Max(_arcRadius, group.Lay(leader, followDistance, lane, _groups.Take(i)));
        }

        foreach (var member in Active)
            if (member.GivenMark is { IsFlanked: true } flank &&
                flank.Placeless.GivesUp(member.Index, Time.time, !Attacks(member) || EngageSpot(member) != null))
                member.Command(AiOrder.Engage);
    }

    // True for a member that is to have a place in the arc of its Focus Fire or Flank order.
    private static bool Attacks(AiVehicle member) => member.Mark != null && Footings.Contains(member.Footing);

    // Keeps a group for the members of each footing on each Focus Fire or Flank order, after those of the members without one.
    private void GroupMarking()
    {
        _groups.RemoveAll(group => group.Mark != null && !Active.Any(group.Takes));
        foreach (var member in Active)
            if (Attacks(member) && !_groups.Any(group => group.Takes(member)))
                _groups.Add(new EngagingGroup(member.Footing, member.Mark));
    }

    // The player's fire cone from its vehicle toward where it aims, out past the threat; none when the leader isn't the
    // player's vehicle or the player aims nowhere.
    private FireLane? FireLane(Vector2 leader, Vector2 threat, float reach)
    {
        if (_leader.GetComponent<Rigidbody2D>() != PlayerUnit.Body() || PlayerAim.Point() is not { } aim || aim == leader)
            return null;
        var ahead = (aim - leader).normalized;
        var length = Mathf.Max((aim - leader).magnitude, (threat - leader).magnitude + reach + FireMargin);
        return new FireLane(AiSquads.Numeric(leader), AiSquads.Numeric(leader + ahead * length), reach + FireMargin, FireCone);
    }

    // The room the vehicles keep from the leader's hull (GiveWay), their mean reach and the player's hull or one as wide as
    // theirs; within three quarters of the follow distance, so the slots lie outside it.
    private float Room(float distance, List<AiVehicle> vehicles)
    {
        var reach = 0f;
        foreach (var vehicle in vehicles)
            reach += vehicle.Reach;
        reach /= vehicles.Count;
        return Mathf.Min(reach + LeaderRoom(reach), distance * 0.75f);
    }

    // The room kept from the leader's hull: the player's reach and margin, or a hull as wide as the vehicles' reach.
    private float LeaderRoom(float reach) =>
        _leader.GetComponent<Rigidbody2D>() == PlayerUnit.Body() && PlayerHull.Passer() is { } player
            ? player.Reach + player.Margin
            : reach + GiveWay.Margin;

    // Away from the members, so their slots start on their side of the leader.
    private static Vector2 InitialHeading(Vector2 leader, List<AiVehicle> members) =>
        members.Count == 0 ? Vector2.zero : leader - members.Aggregate(Vector2.zero, (sum, member) => sum + member.Position) / members.Count;
}

/// <summary>
///     The squads of player-side AI vehicles that follow a vehicle (<see cref="AiSquad" />). Vehicles following anything
///     else, such as an enemy-side vehicle following the goal the force director moves, belong to none.
/// </summary>
internal static class AiSquads
{
    // How far an opponent's line of fire goes, its cone either side in degrees, and the room beyond a vehicle's reach kept from it.
    private const float OpponentFireLength = 120f;
    private const float OpponentFireCone = 5f;
    private const float OpponentFireMargin = 2f;

    private static readonly Dictionary<Transform, AiSquad?> Squads = new();

    /// <summary>The squad of <paramref name="vehicle" />, refreshed this frame; null if it belongs to none.</summary>
    public static AiSquad? Of(AiVehicle vehicle)
    {
        var leader = vehicle.Leader;
        if (vehicle.Side != UnitSide.Player || leader == null)
            return null;
        if (!Squads.TryGetValue(leader, out var squad))
        {
            foreach (var gone in Squads.Keys.Where(key => key == null).ToList())
                Squads.Remove(gone);
            squad = leader.GetComponent<Rigidbody2D>() == null ? null : new AiSquad(leader, Following(leader));
            Squads[leader] = squad;
        }

        squad?.Refresh();
        return squad;
    }

    /// <summary>The player-side vehicles following <paramref name="leader" />, in spawn order.</summary>
    public static List<AiVehicle> Following(Transform leader) => Following(leader, []);

    /// <summary>Fills <paramref name="into" /> with the player-side vehicles following <paramref name="leader" />, in spawn order.</summary>
    public static List<AiVehicle> Following(Transform leader, List<AiVehicle> into)
    {
        into.Clear();
        var all = AiVehicles.All;
        for (var i = 0; i < all.Count; i++)
            if (all[i].Side == UnitSide.Player && all[i].Leader == leader)
                into.Add(all[i]);
        return into;
    }

    /// <summary>
    ///     The ground the opponent at <paramref name="threat" /> fires over: the way from it through the vehicle of
    ///     <paramref name="side" /> nearest to it, which opponents fire at, and on past it, as wide as the
    ///     <paramref name="reach" /> of who keeps out of it. None while that vehicle is one of <paramref name="evading" />: its
    ///     fire follows them.
    /// </summary>
    public static FireLane? OpponentLane(Vector2 threat, UnitSide side, float reach, Func<AiVehicle, bool> evading)
    {
        Vector2? nearest = side == UnitSide.Player ? PlayerUnit.Position() : null;
        AiVehicle? vehicle = null;
        foreach (var other in AiVehicles.OnSide(side))
        {
            if (other.IsDestroyed || other.IsStoodDown || nearest is { } at && (at - threat).sqrMagnitude <= (other.Position - threat).sqrMagnitude)
                continue;
            nearest = other.Position;
            vehicle = other;
        }

        if (nearest is not { } mark || mark == threat || vehicle != null && evading(vehicle))
            return null;
        return new FireLane(Numeric(threat), Numeric(threat + (mark - threat).normalized * OpponentFireLength), reach + OpponentFireMargin, OpponentFireCone);
    }

    public static Numerics.Vector2 Numeric(Vector2 v) => new(v.x, v.y);

    public static Vector2 Unity(Numerics.Vector2 v) => new(v.X, v.Y);
}
