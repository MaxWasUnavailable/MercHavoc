using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a recover objective. The cargo is an <see cref="InteractionSpot" /> at the objective's place, its prompt
///     the objective's label, which the interact key picks up. The player's unit then carries it: the place moves to the
///     delivery point (<see cref="ObjectiveSpec.DeliverTo" />, picked beyond the delivery radius of the cargo,
///     <see cref="ObjectivePlaces.PickDelivery" />), and the check measures the distance from the player's unit to it. With
///     no such point the objective fails at the pick-up. The cargo goes down with the unit, whose loss ends the contract.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class RecoverTarget : PlacedTarget
{
    private InteractionSpot _cargo = null!;

    /// <summary>True once the player's unit has picked up the cargo.</summary>
    public bool Carried { get; private set; }

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        _cargo = new InteractionSpot(objects.transform, "Cargo", objective.Label, PickUp);
    }

    /// <inheritdoc />
    protected override ObjectiveInput Input(Vector2? player) =>
        new(Time.deltaTime, Carried && player is { } position ? Vector2.Distance(position, Objects.transform.position) : null) { Carried = Carried };

    /// <inheritdoc />
    protected override void Placed(IReadOnlyList<Vector3> places) => _cargo.WarnOfOthers(Objective.Id);

    // Picks the delivery point first and only then takes the cargo aboard, so a pick-up never delivers it on the spot. When
    // there is no delivery point beyond the delivery radius of the cargo, or picking one throws, the objective fails.
    private void PickUp()
    {
        if (Carried || TargetCompleted || TargetFailed)
            return;

        try
        {
            var deliverTo = Objective.Spec!.DeliverTo ?? ObjectiveSpec.DefaultDelivery;
            var cargo = Objects.transform.position;
            var (candidates, where) = ScenePlaces.Candidates(Objective.Id, deliverTo);
            var index = ObjectivePlaces.PickDelivery(candidates.Select(c => ScenePlaces.ToVector(c)).ToList(), ScenePlaces.ToVector(cargo),
                Objective.Spec.Radius, $"{Seed}/deliver");
            if (index is not { } picked)
            {
                Fail($"{where} offers no delivery point farther than {Objective.Spec.Radius:0} from the cargo");
                return;
            }

            var point = candidates[picked];
            Objects.transform.position = point;
            _cargo.Object.SetActive(false);
            Carried = true;
            MercHavocPlugin.Log.Info($"Objective '{Objective.Id}': cargo picked up; deliver it to {where} " +
                                     $"({point.x:0}, {point.y:0}), offset ({point.x - cargo.x:0}, {point.y - cargo.y:0}) from the cargo");
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Objective '{Objective.Id}': picking up the cargo failed", e);
            Fail("picking up the cargo failed");
        }
    }

    private void Fail(string reason)
    {
        MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}' failed: {reason}");
        Objects.SetActive(false);
        OnTargetFailed();
    }
}
