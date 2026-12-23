using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a recover objective. The cargo is an <see cref="InteractionSpot" /> at the objective's place, its prompt
///     the objective's label, which the interact key picks up. The place keeps away from the candidates of the delivery
///     point (<see cref="ObjectiveSpec.DeliverTo" />, <see cref="ObjectivePlaces.PickCargo" />). The player's unit then
///     carries it: the place moves to the delivery point, picked beyond the delivery radius of the cargo where there is one
///     (<see cref="ObjectivePlaces.PickDelivery" />), and the check measures the distance from the player's unit to it. The
///     cargo, the target's <c>Target</c>, has the objective's marks until it is picked up; the delivery point is then marked
///     as a place to go. The cargo goes down with the unit, whose loss ends the contract.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
internal sealed class RecoverTarget : PlacedTarget
{
    private InteractionSpot _cargo = null!;
    private GameObject _delivery = null!;

    /// <summary>True once the player's unit has picked up the cargo.</summary>
    public bool Carried { get; private set; }

    /// <summary>Where the cargo the player's unit carries is delivered; null while it carries none.</summary>
    public static Vector2? Delivery() =>
        ContractRun.Objectives().SelectMany(o => o.Targets ?? []).OfType<RecoverTarget>()
            .Where(t => t.Carried && !t.TargetCompleted && !t.TargetFailed)
            .Select(t => (Vector2?)t.Objects.transform.position).FirstOrDefault();

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        _cargo = new InteractionSpot(objects.transform, "Cargo", objective.Label, PickUp);
        Target = _cargo.Object;
        _delivery = new GameObject("Delivery");
        _delivery.transform.SetParent(objects.transform, false);
        _delivery.SetActive(false);
        Markers = [MarkerTarget.For(_delivery, transform.parent, new MarkLook(ObjectiveTask.Move, objective.Required))];
    }

    /// <inheritdoc />
    protected override IReadOnlyList<Vector3> Pick(IReadOnlyList<Vector3> candidates, Vector2? player) =>
    [
        candidates[ObjectivePlaces.PickCargo(Vectors(candidates), Vectors(Deliveries().Places), player is { } from ? ScenePlaces.ToVector(from) : null, Seed)]
    ];

    /// <inheritdoc />
    protected override ObjectiveInput Input(Vector2? player) =>
        new(Time.deltaTime, Carried && player is { } position ? Vector2.Distance(position, Objects.transform.position) : null) { Carried = Carried };

    /// <inheritdoc />
    protected override void Placed(IReadOnlyList<Vector3> places) => _cargo.WarnOfOthers(Objective.Id);

    // Picks the delivery point before the cargo is aboard, so a pick-up doesn't deliver it on the spot.
    private void PickUp()
    {
        if (Carried || TargetCompleted || TargetFailed)
            return;

        var cargo = Objects.transform.position;
        var (point, where) = DeliveryPoint(cargo);
        Objects.transform.position = point;
        _cargo.Object.SetActive(false);
        _delivery.SetActive(true);
        Carried = true;
        MercHavocPlugin.Log.Info($"Objective '{Objective.Id}': cargo picked up; deliver it to {where} " +
                                 $"({point.x:0}, {point.y:0}), offset ({point.x - cargo.x:0}, {point.y - cargo.y:0}) from the cargo");
    }

    // The delivery point and how its placement reads in the log; the cargo's own place, which delivers it at the pick-up,
    // when the map offers none.
    private (Vector3 Point, string Where) DeliveryPoint(Vector3 cargo)
    {
        try
        {
            var (candidates, where) = Deliveries();
            if (candidates.Count > 0)
                return (candidates[ObjectivePlaces.PickDelivery(Vectors(candidates), ScenePlaces.ToVector(cargo), Objective.Spec!.Radius, $"{Seed}/deliver")], where);
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': the map has no delivery point for it");
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Objective '{Objective.Id}': picking the delivery point failed", e);
        }

        return (cargo, "the cargo's own place");
    }

    private (List<Vector3> Places, string Where) Deliveries() =>
        ScenePlaces.Candidates(Objective.Id, Objective.Spec!.DeliverTo ?? ObjectiveSpec.DefaultDelivery);

    private static List<Numerics.Vector2> Vectors(IEnumerable<Vector3> places) => places.Select(p => ScenePlaces.ToVector(p)).ToList();
}
