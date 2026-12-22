using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The target of a rest objective: counts the pieces of the objective it goes on with beyond its share (<see cref="ShareTarget.Tally" />).</summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class RestTarget : ContractTarget
{
    private ShareTarget? _share;

    /// <inheritdoc />
    protected override ObjectiveInput? Input()
    {
        if (_share == null)
            _share = ShareTarget.Of(Objective.Spec!.Rest!.Of);
        return _share == null ? null : new ObjectiveInput(Time.deltaTime, null) { Pieces = _share.Tally() };
    }
}
