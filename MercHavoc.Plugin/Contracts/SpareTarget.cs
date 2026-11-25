using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The target of a spare objective: counts the destroyed units of the contract's force with its tag (<see cref="ForceDirector.Tally" />).</summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class SpareTarget : ContractTarget
{
    /// <inheritdoc />
    protected override ObjectiveInput? Input() =>
        ForceDirector.Tally(Objective.Spec!.Tag) is { } targets
            ? new ObjectiveInput(Time.deltaTime, null) { Targets = targets, MissionCompleted = MissionCompleted() }
            : null;
}
