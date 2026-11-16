using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The target of a survive objective: counts mission time (scaled, so a pause doesn't count).</summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class SurviveTarget : ContractTarget
{
    /// <inheritdoc />
    protected override ObjectiveInput? Input() => new ObjectiveInput(Time.deltaTime, null);
}
