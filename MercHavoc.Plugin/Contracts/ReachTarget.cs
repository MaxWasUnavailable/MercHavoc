using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a reach objective: measures the distance from the player's unit to the objective's place and, when the
///     place has to be clear (<see cref="ObjectiveSpec.Clear" />), looks four times a second for living enemy units
///     (<see cref="EnemyUnits" />) within its radius.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class ReachTarget : PlacedTarget
{
    private const float LookInterval = 0.25f;

    private float _nextLook;
    private bool _contested;

    /// <inheritdoc />
    protected override ObjectiveInput Input(Vector2? player) =>
        new(Time.deltaTime, player is { } position ? Vector2.Distance(position, Objects.transform.position) : null) { Contested = Contested() };

    private bool Contested()
    {
        if (!Objective.Spec!.Clear || Time.time < _nextLook)
            return _contested;
        _nextLook = Time.time + LookInterval;
        _contested = EnemyUnits.Living().Any(e => Vector2.Distance(e.Position, Objects.transform.position) <= Objective.Spec.Radius);
        return _contested;
    }
}
