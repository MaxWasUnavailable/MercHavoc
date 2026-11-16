using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a destroy objective: counts the units of the contract's force it destroys
///     (<see cref="ForceDirector.Tally" />), and fails when the force can't field them. The objective's objects are the
///     target's <c>Target</c> from the start, so the game gives it a HUD indicator, and follow a living unit it counts
///     (<see cref="ForceDirector.TargetPosition" />), so the tac map, radar and HUD mark it; they are hidden while none is
///     in the field.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class DestroyTarget : ContractTarget
{
    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        Target = objects;
    }

    /// <inheritdoc />
    protected override ObjectiveInput? Input()
    {
        var tag = Objective.Spec!.Tag;
        if (ForceDirector.Tally(tag) is not { } targets)
            return null;
        if (targets.Unfieldable)
            MercHavocPlugin.Log.Error($"Objective '{Objective.Id}': the force can't field the units it counts; it fails");

        var position = ForceDirector.TargetPosition(tag);
        if (position is { } at)
            Objects.transform.position = at;
        if (Objects.activeSelf != position.HasValue)
            Objects.SetActive(position.HasValue);
        return new ObjectiveInput(Time.deltaTime, null) { Targets = targets };
    }
}
