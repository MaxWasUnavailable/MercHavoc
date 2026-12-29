using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The target of an allies objective: counts the contract's allies lost (<see cref="AllyGroup.Tally" />).</summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class AlliesTarget : ContractTarget
{
    /// <inheritdoc />
    protected override ObjectiveInput? Input() =>
        AllyGroup.Tally is { } allies
            ? new ObjectiveInput(Time.deltaTime, null) { Targets = allies, MissionCompleted = MissionCompleted() }
            : null;
}
