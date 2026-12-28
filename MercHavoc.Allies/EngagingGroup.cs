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
///     opponent is in sight and out of the player's fire cone. They keep to one opponent among several about as near
///     (<see cref="FacedOpponent{T}" />), so that they don't change sides. The arc's radius is the members' mean engage distance, or the leader's
///     distance from the opponent if that is nearer; members standing off keep the whole engage distance, out of the
///     opponent's line of fire at the other vehicles of their side.
/// </summary>
internal sealed class EngagingGroup
{
    private readonly Footing _footing;
    private readonly List<(int Id, Numerics.Vector2 Position)> _members = [];
    private readonly FacedOpponent<Collider2D> _faced = new(memory: 0f);
    private readonly List<(Collider2D Opponent, float Distance)> _seen = [];
    private readonly List<Numerics.Vector2> _taken = [];
    private readonly Func<Numerics.Vector2, bool> _usable;
    private AiVehicle? _probe;
    private float _engageDistance;
    private float _spacing;
    private FireLane? _opponentLane;

    public EngagingGroup(Footing footing)
    {
        _footing = footing;
        _usable = Usable;
    }

    /// <summary>Where the members stand.</summary>
    public SquadPositions Positions { get; } = new();

    /// <summary>The opponent the members stand round; null while none of them engages.</summary>
    public Collider2D? Threat { get; private set; }

    /// <summary>The members' widest reach.</summary>
    public float Reach { get; private set; }

    /// <summary>Takes in the engaging ones of <paramref name="members" /> that stand as the group does.</summary>
    public void Gather(List<AiVehicle> members, Vector2 leader)
    {
        _members.Clear();
        _seen.Clear();
        _probe = null;
        _engageDistance = 0f;
        Reach = 0f;
        foreach (var member in members)
        {
            if (member.ActingOn != AiOrder.Engage || member.Footing != _footing || member.EngageTarget is not { } target ||
                _members.Count >= SquadPositions.MaxMembers)
                continue;
            _members.Add((member.Index, AiSquads.Numeric(member.Position)));
            _engageDistance += member.Tuning.EngageDistance;
            Reach = Mathf.Max(Reach, member.Reach);
            _seen.Add((target, ((Vector2)target.bounds.center - leader).magnitude));
            if (_probe == null)
                _probe = member;
        }

        Threat = AiSquad.Choose(_faced, _seen);

        if (_members.Count > 0)
            _engageDistance /= _members.Count;
    }

    /// <summary>
    ///     Lays the arc round <see cref="Threat" />, out of the player's <paramref name="lane" /> and clear of the spots of
    ///     <paramref name="before" />; returns its radius.
    /// </summary>
    public float Lay(Vector2 leader, float followDistance, FireLane? lane, IEnumerable<EngagingGroup> before)
    {
        var threat = (Vector2)Threat!.bounds.center;
        var standsOff = _footing == Footing.StandOff;
        var radius = standsOff ? _engageDistance : Mathf.Clamp((leader - threat).magnitude, followDistance, _engageDistance);
        _spacing = Mathf.Max(followDistance, 2f * Reach + GiveWay.Margin);
        _opponentLane = standsOff ? AiSquads.OpponentLane(threat, _probe!.Side, Reach, Holds) : null;
        _taken.Clear();
        foreach (var group in before)
            foreach (var (id, _) in group._members)
                if (group.Positions.TryGet(id, out var spot))
                    _taken.Add(spot);
        Positions.Lay(new SquadArc(AiSquads.Numeric(threat), AiSquads.Numeric(leader - threat), radius, _spacing), _members, lane, _usable);
        return radius;
    }

    /// <summary>Forgets the members and their spots.</summary>
    public void Clear()
    {
        _members.Clear();
        Positions.Clear();
        _faced.Forget();
        Threat = null;
        _probe = null;
    }

    private bool Holds(AiVehicle vehicle) => _members.Any(member => member.Id == vehicle.Index);

    private bool Usable(Numerics.Vector2 point)
    {
        if (_probe == null || Threat == null || _opponentLane is { } lane && lane.Holds(point))
            return false;
        foreach (var taken in _taken)
            if (Numerics.Vector2.Distance(taken, point) < _spacing)
                return false;
        return _probe.FiringSpot(AiSquads.Unity(point), Threat);
    }
}
