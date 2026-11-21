using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     A squad: the player-side AI vehicles following one vehicle, each holding the formation slot of its place among them
///     in spawn order (<see cref="SquadFormation" />), and what they read from their leader's movement
///     (<see cref="SquadLead" />). Destroyed members stay in, so every member keeps its slot.
/// </summary>
internal sealed class AiSquad
{
    private readonly Transform _leader;
    private int _frame = -1;

    public AiSquad(Transform leader, List<AiVehicle> members)
    {
        _leader = leader;
        Members = members;
        var position = (Vector2)leader.position;
        Lead = new SquadLead(AiSquads.Numeric(position), AiSquads.Numeric(InitialHeading(position, members)));
    }

    /// <summary>The leader's movement, observed once a frame.</summary>
    public SquadLead Lead { get; }

    /// <summary>The members in spawn order, gathered once a frame.</summary>
    public List<AiVehicle> Members { get; private set; }

    /// <summary>Gathers the members and observes the leader, once a frame.</summary>
    public void Refresh()
    {
        if (_frame == Time.frameCount)
            return;
        _frame = Time.frameCount;
        Members = AiSquads.Following(_leader);
        Lead.Observe(AiSquads.Numeric(_leader.position), Time.time);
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
