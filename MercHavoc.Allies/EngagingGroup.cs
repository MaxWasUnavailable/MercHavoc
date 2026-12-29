using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     The engaging members of a squad that stand alike (<see cref="AiVehicle.Footing" />) and their arc
///     (<see cref="SquadPositions" />) round the opponent nearest the leader that one of them has, facing the leader, where the
///     opponent, or the place it was last seen at, is in sight and out of the player's fire cone. They keep to one opponent among
///     several about as near (<see cref="FacedOpponent{T}" />), so that they don't change sides. The arc's radius is the members'
///     mean engage distance, or the leader's distance from the opponent if that is nearer; members standing off keep the whole
///     engage distance, out of the opponent's line of fire at the other vehicles of their side. Places that see the opponent with
///     room to spare (<see cref="AiVehicle.SeesAround" />) go before others, and a member that stands at its place without sight
///     of the opponent gets another (<see cref="BlindPlaces" />).
///     Members on one Focus Fire or Flank order (<see cref="MarkedOpponent" />) stand round its opponent instead, where it was last
///     seen. On Flank that is at their whole engage distance and across the line from it to the leader, on the side with places
///     for the most of them and of two alike the nearer. They keep to that side while it has a place for each.
/// </summary>
internal sealed class EngagingGroup
{
    // How far round from square to the line to the leader a place on the flank lies, in degrees.
    private const float FlankSweep = 45f;

    // How far a place on the flank is from the other opponents the squad sees, as a part of the arc's radius.
    private const float OthersFraction = 0.75f;

    private readonly Footing _footing;
    private readonly List<(int Id, Numerics.Vector2 Position)> _members = [];
    private readonly FacedOpponent<Collider2D> _faced = new(memory: 0f);
    private readonly List<(Collider2D Opponent, float Distance)> _seen = [];
    private readonly List<Numerics.Vector2> _taken = [];
    private readonly Func<Numerics.Vector2, bool> _usable;
    private readonly Func<Numerics.Vector2, bool> _roomy;
    private readonly BlindPlaces _blind = new();
    private AiVehicle? _probe;
    private Collider2D? _opponent;
    private Vector2 _opponentAt;
    private bool _inSight;
    private float _engageDistance;
    private float _spacing;
    private FireLane? _opponentLane;
    private Vector2 _across;
    private float _fromOthers;

    public EngagingGroup(Footing footing, MarkedOpponent? mark = null)
    {
        _footing = footing;
        Mark = mark;
        _usable = Usable;
        _roomy = point => _probe != null && Threat is { } threat && _probe.SeesAround(AiSquads.Unity(point), threat);
    }

    /// <summary>What the members' Focus Fire or Flank order is about; null for members that engage without one.</summary>
    public MarkedOpponent? Mark { get; }

    /// <summary>Where the members stand.</summary>
    public SquadPositions Positions { get; } = new();

    /// <summary>
    ///     Where the opponent the members stand round is, or was last seen while their squad doesn't have it in sight; null while
    ///     none of them engages.
    /// </summary>
    public Vector2? Threat =>
        _members.Count == 0 ? null
        : Mark != null ? Mark.At
        : _opponent == null ? null
        : _inSight ? (Vector2)_opponent.bounds.center
        : _opponentAt;

    /// <summary>The members' widest reach.</summary>
    public float Reach { get; private set; }

    /// <summary>True if <paramref name="member" /> stands with this group.</summary>
    public bool Takes(AiVehicle member) =>
        member.ActingOn == AiOrder.Engage && member.Footing == _footing && member.Mark == Mark && (Mark != null || member.EngageTarget != null);

    /// <summary>Gathers the members among <paramref name="members" /> and the opponent they stand round.</summary>
    public void Gather(List<AiVehicle> members, Vector2 leader)
    {
        _members.Clear();
        _seen.Clear();
        _probe = null;
        _engageDistance = 0f;
        Reach = 0f;
        foreach (var member in members)
        {
            if (!Takes(member) || _members.Count >= SquadPositions.MaxMembers)
                continue;
            _members.Add((member.Index, AiSquads.Numeric(member.Position)));
            _engageDistance += member.Tuning.EngageDistance;
            Reach = Mathf.Max(Reach, member.Reach);
            if (Mark == null && member.EngageTarget is { } target)
                _seen.Add((target, (member.TargetAt - leader).magnitude));
            if (_probe == null)
                _probe = member;
        }

        if (Mark == null)
        {
            _opponent = AiSquad.Choose(_faced, _seen);
            _inSight = false;
            foreach (var member in members)
            {
                if (_inSight || member.EngageTarget != _opponent || !Takes(member))
                    continue;
                _opponentAt = member.TargetAt;
                _inSight = !member.IsTargetOutOfSight;
            }
        }

        if (_members.Count > 0)
            _engageDistance /= _members.Count;
        LookForBlind(members);
    }

    // Has the members that stand at their places without sight of the opponent give them up.
    private void LookForBlind(List<AiVehicle> members)
    {
        if (Threat is not { } threat)
            return;
        _blind.Around(AiSquads.Numeric(threat));
        foreach (var member in members)
            if (Takes(member) && Positions.TryGet(member.Index, out var place))
                _blind.See(member.Index, Time.time, place, member.StandsBlind(threat));
    }

    /// <summary>
    ///     Lays the arc round <see cref="Threat" />, out of the player's <paramref name="lane" /> and clear of the spots of
    ///     <paramref name="before" />; returns its radius.
    /// </summary>
    public float Lay(Vector2 leader, float followDistance, FireLane? lane, IEnumerable<EngagingGroup> before)
    {
        var threat = Threat!.Value;
        var standsOff = _footing == Footing.StandOff;
        var flanked = Mark is { IsFlanked: true };
        var radius = standsOff || flanked ? _engageDistance : Mathf.Clamp((leader - threat).magnitude, followDistance, _engageDistance);
        _spacing = Mathf.Max(followDistance, 2f * Reach + GiveWay.Margin);
        _opponentLane = standsOff ? AiSquads.OpponentLane(threat, _probe!.Side, Reach, Holds) : null;
        _taken.Clear();
        foreach (var group in before)
            foreach (var (id, _) in group._members)
                if (group.Positions.TryGet(id, out var spot))
                    _taken.Add(spot);
        if (flanked)
            LayFlank(Mark!, Vector2.Perpendicular(threat - leader), radius, lane);
        else
            Positions.Lay(new SquadArc(AiSquads.Numeric(threat), AiSquads.Numeric(leader - threat), radius, _spacing), _members, lane, _usable, _roomy);
        return radius;
    }

    /// <summary>Forgets the members and their spots.</summary>
    public void Clear()
    {
        _members.Clear();
        Positions.Clear();
        _faced.Forget();
        _blind.Clear();
        _opponent = null;
        _probe = null;
    }

    // Lays the arc on the side the flank has while that has a place for each member. Else it goes where it has the most: clear of
    // the other opponents the squad sees before near them, and on the side it has, or the nearer one, before the other. left is
    // the way to the opponent's left side as the leader sees it.
    private void LayFlank(MarkedOpponent flank, Vector2 left, float radius, FireLane? lane)
    {
        var clear = radius * OthersFraction;
        if (flank.Side != 0 && LaySide(flank.Side, flank.ClearOfOthers ? clear : 0f) == _members.Count)
            return;

        var near = flank.Side != 0 ? flank.Side
            : _members.Sum(member => Vector2.Dot(AiSquads.Unity(member.Position) - flank.At, left)) >= 0f ? 1 : -1;
        var best = (Places: 0, Side: 0, FromOthers: 0f);
        foreach (var (side, fromOthers) in new[] { (near, clear), (-near, clear), (near, 0f), (-near, 0f) })
        {
            Positions.Clear();
            var places = LaySide(side, fromOthers);
            if (places > best.Places)
                best = (places, side, fromOthers);
            if (places == _members.Count)
                break;
        }

        flank.Side = best.Side;
        flank.ClearOfOthers = best.FromOthers > 0f;
        if (best.Places > 0 && best.Places < _members.Count)
        {
            Positions.Clear();
            LaySide(best.Side, best.FromOthers);
        }

        int LaySide(int side, float fromOthers)
        {
            _fromOthers = fromOthers;
            _across = left.normalized * side;
            Positions.Lay(new SquadArc(AiSquads.Numeric(flank.At), AiSquads.Numeric(_across), radius, _spacing), _members, lane, _usable, _roomy);
            return Positions.Count;
        }
    }

    private bool Holds(AiVehicle vehicle) => _members.Any(member => member.Id == vehicle.Index);

    private bool Usable(Numerics.Vector2 point)
    {
        if (_probe == null || Threat is not { } threat || _opponentLane is { } lane && lane.Holds(point) || _blind.Holds(point))
            return false;
        foreach (var taken in _taken)
            if (Numerics.Vector2.Distance(taken, point) < _spacing)
                return false;
        var at = AiSquads.Unity(point);
        if (Mark == null && _inSight)
            return _probe.FiringSpot(at, _opponent!);
        if (Mark is { IsFlanked: true } && (Vector2.Angle(at - threat, _across) > FlankSweep || Mark.FromOthers(at) < _fromOthers))
            return false;
        return _probe.AttackSpot(at, threat);
    }
}
