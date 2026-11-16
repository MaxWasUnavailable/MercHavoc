using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The target of a reach objective: measures the distance from the player's unit to the objective's place.</summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class ReachTarget : PlacedTarget
{
    /// <inheritdoc />
    protected override ObjectiveInput Input(Vector2? player) =>
        new(Time.deltaTime, player is { } position ? Vector2.Distance(position, Objects.transform.position) : null);
}
