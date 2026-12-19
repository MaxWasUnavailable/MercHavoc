using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     A squad: the player-side AI vehicles following one vehicle, what they read from their leader's movement
///     (<see cref="SquadLead" />), the place each member keeps in the squad's arc or file (<see cref="SquadSlots" />),
///     given to the members still in the fight by least travel, and where the engaging members stand
///     (<see cref="Positions" />).
/// </summary>
internal sealed class AiSquad
{
    // How often the engaging members' spots are checked, in seconds.
    private const float LayInterval = 0.5f;

    // The player's fire cone either side of its aim, in degrees, and the room beyond the members' reach kept from it.
    private const float FireCone = 10f;
    private const float FireMargin = 2f;

    private readonly Transform _leader;
    private readonly List<(int Id, Numerics.Vector2 Position)> _engaging = [];
    private readonly Func<Numerics.Vector2, bool> _firingSpot;
    private AiVehicle? _probe;
    private Collider2D? _threat;
    private float _nextLay;
    private int _frame = -1;

    public AiSquad(Transform leader, List<AiVehicle> members)
    {
        _leader = leader;
        _firingSpot = point => _probe != null && _threat != null && _probe.FiringSpot(AiSquads.Unity(point), _threat);
        Members = members;
        var position = (Vector2)leader.position;
        Lead = new SquadLead(AiSquads.Numeric(position), AiSquads.Numeric(InitialHeading(position, members)));
    }

    /// <summary>The leader's movement, observed once a frame.</summary>
    public SquadLead Lead { get; }

    /// <summary>The places the members keep, and whether the squad files.</summary>
    public SquadSlots Slots { get; } = new();

    /// <summary>
    ///     Where the engaging members stand: an arc round the opponent nearest the leader, facing the leader, at the
    ///     members' engage distance or the leader's distance from it if that is nearer, out of the player's fire cone and
    ///     where the opponent is in sight.
    /// </summary>
    public SquadPositions Positions { get; } = new();

    /// <summary>The members in spawn order, gathered once a frame.</summary>
    public List<AiVehicle> Members { get; private set; }

    /// <summary>The members still in the fight, gathered once a frame.</summary>
    public List<AiVehicle> Active { get; private set; } = [];

    /// <summary>
    ///     Gathers the members, observes the leader and gives the members still in the fight their places, once a frame; the
    ///     places are laid out at the members' mean follow distance.
    /// </summary>
    public void Refresh()
    {
        if (_frame == Time.frameCount)
            return;
        _frame = Time.frameCount;
        Members = AiSquads.Following(_leader);
        Active = Members.Where(member => !member.IsDestroyed && !member.IsStoodDown).ToList();
        var leader = AiSquads.Numeric(_leader.position);
        Lead.Observe(leader, Time.time);
        if (Active.Count == 0)
            return;
        var distance = Active.Average(member => member.Behaviour.Tuning.FollowDistance);
        Slots.Assign(Time.time, Active.Select(member => (member.Index, AiSquads.Numeric(member.Position))).ToList(), Lead.Heading, leader,
            Room(distance), (place, files) => files ? SquadFormation.Column(leader, Lead.Heading, place, distance) : SquadFormation.Slot(leader, Lead.Heading, place, distance));
        if (Time.time >= _nextLay)
        {
            _nextLay = Time.time + LayInterval;
            LayEngaging(distance);
        }
    }

    // Lays the engaging members' arc round the opponent nearest the leader that one of them has.
    private void LayEngaging(float followDistance)
    {
        var leader = (Vector2)_leader.position;
        _engaging.Clear();
        _threat = null;
        _probe = null;
        var engageDistance = 0f;
        var reach = 0f;
        foreach (var member in Active)
        {
            if (member.ActingOn != AiOrder.Engage || member.EngageTarget is not { } target || _engaging.Count >= SquadPositions.MaxMembers)
                continue;
            _engaging.Add((member.Index, AiSquads.Numeric(member.Position)));
            engageDistance += member.Behaviour.Tuning.EngageDistance;
            reach = Mathf.Max(reach, member.Reach);
            if (_threat == null || ((Vector2)target.bounds.center - leader).sqrMagnitude < ((Vector2)_threat.bounds.center - leader).sqrMagnitude)
            {
                _threat = target;
                _probe = member;
            }
        }

        if (_threat == null)
        {
            Positions.Clear();
            return;
        }

        var threat = (Vector2)_threat.bounds.center;
        var radius = Mathf.Clamp((leader - threat).magnitude, followDistance, engageDistance / _engaging.Count);
        var spacing = Mathf.Max(followDistance, 2f * reach + GiveWay.Margin);
        Positions.Lay(new SquadArc(AiSquads.Numeric(threat), AiSquads.Numeric(leader - threat), radius, spacing), _engaging,
            FireLane(leader, threat, reach), _firingSpot);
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

    // The room the members keep from the leader's hull (GiveWay), their mean reach and the player's hull or one as wide as
    // theirs; within three quarters of the follow distance, so the slots lie outside it.
    private float Room(float distance)
    {
        var reach = Active.Average(member => member.Reach);
        var leader = _leader.GetComponent<Rigidbody2D>() == PlayerUnit.Body() && PlayerHull.Passer() is { } player
            ? player.Reach + player.Margin
            : reach + GiveWay.Margin;
        return Mathf.Min(reach + leader, distance * 0.75f);
    }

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
    public static List<AiVehicle> Following(Transform leader) =>
        AiVehicles.All.Where(v => v.Side == UnitSide.Player && v.Leader == leader).ToList();

    public static Numerics.Vector2 Numeric(Vector2 v) => new(v.x, v.y);

    public static Vector2 Unity(Numerics.Vector2 v) => new(v.X, v.Y);
}
