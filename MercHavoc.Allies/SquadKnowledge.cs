using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     What a vehicle and those that follow it know of their opponents (Common's <see cref="KnownOpponents{T}" />, by hitbox),
///     from what they see (<see cref="SquadEyes" />). A vehicle nobody follows knows what it sees itself.
/// </summary>
internal sealed class SquadKnowledge
{
    private static readonly Dictionary<Transform, SquadKnowledge> ByLeader = new();

    private readonly Transform _leader;
    private readonly SquadEyes _eyes = new();
    private readonly List<(Collider2D Opponent, Numerics.Vector2 At)> _sighted = [];
    private float _nextLook;

    private SquadKnowledge(Transform leader) => _leader = leader;

    /// <summary>The opponents they know of.</summary>
    public KnownOpponents<Collider2D> Opponents { get; } = new(Fights);

    /// <summary>What <paramref name="leader" /> and those that follow it know.</summary>
    public static SquadKnowledge Of(Transform leader)
    {
        if (ByLeader.TryGetValue(leader, out var knowledge))
            return knowledge;
        foreach (var gone in ByLeader.Keys.Where(key => key == null).ToList())
            ByLeader.Remove(gone);
        return ByLeader[leader] = new SquadKnowledge(leader);
    }

    /// <summary>Takes note of the opponents they have in sight, those the followers fire on included, if it is time to.</summary>
    public void Look()
    {
        if (Time.time < _nextLook)
            return;
        _nextLook = Time.time + SquadEyes.LookInterval;
        _eyes.Open(_leader);
        _eyes.Opponents(_sighted);
        var vehicles = AiVehicles.All;
        for (var i = 0; i < vehicles.Count; i++)
            if (vehicles[i] is { Side: UnitSide.Player, Rear: false, IsEngaged: true } vehicle && vehicle.Leader == _leader)
                _sighted.Add((vehicle.EngageTarget!, AiSquads.Numeric(vehicle.TargetAt)));
        Opponents.Observe(Time.time, _sighted, _eyes.Sees);
    }

    private static bool Fights(Collider2D opponent) =>
        opponent != null && opponent.isActiveAndEnabled && opponent.gameObject.layer == UnitSide.Player.OpposingLayer() &&
        !AiVehicles.IsUnnoticed(opponent.gameObject);
}
