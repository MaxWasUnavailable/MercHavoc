using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     The squads of AI vehicles: the vehicles that follow one leader, each holding the formation slot of its place in
///     spawn order (<see cref="SquadFormation" />), and what the squad reads from its leader's movement
///     (<see cref="SquadLead" />), shared by its members.
/// </summary>
internal static class AiSquads
{
    private static readonly Dictionary<Transform, SquadLead> Leads = new();

    /// <summary>
    ///     The vehicles following <paramref name="leader" />, in spawn order. Destroyed ones stay in, so every member keeps
    ///     its slot.
    /// </summary>
    public static List<AiVehicle> Members(Transform leader) => AiVehicles.All.Where(v => v.Leader == leader).ToList();

    /// <summary>
    ///     The movement of <paramref name="leader" />, observed now. A new leader is taken to head away from its members, or
    ///     against the way the first of them faces when they stand on it, so their slots start on their side of it.
    /// </summary>
    public static SquadLead Lead(Transform leader, IReadOnlyList<AiVehicle> members)
    {
        var position = (Vector2)leader.position;
        if (!Leads.TryGetValue(leader, out var lead))
        {
            foreach (var gone in Leads.Keys.Where(key => key == null).ToList())
                Leads.Remove(gone);
            var centre = members.Aggregate(Vector2.zero, (sum, member) => sum + member.Position) / members.Count;
            var heading = position - centre;
            if (heading.magnitude < 1f)
                heading = -members[0].Facing;
            lead = new SquadLead(Numeric(position), Numeric(heading));
            Leads[leader] = lead;
        }

        lead.Observe(Numeric(position), Time.time);
        return lead;
    }

    public static Numerics.Vector2 Numeric(Vector2 v) => new(v.x, v.y);

    public static Vector2 Unity(Numerics.Vector2 v) => new(v.X, v.Y);
}
