using System;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using UnityEngine.Events;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The target of a recover objective. The cargo is an <c>InteractableEvent</c> with a trigger collider on the
///     interactables' layer at the objective's place, so the player's <c>Interactor</c> selects it within reach, the HUD
///     shows its prompt, the objective's label (<c>HudPromptHandler</c>), and the interact key
///     (<c>PlayerInputController.OnInteract</c>) picks it up. The player's unit then carries it: the place moves to the
///     delivery point (<see cref="ObjectiveSpec.DeliverTo" />, picked beyond the delivery radius of the cargo,
///     <see cref="ObjectivePlaces.PickDelivery" />), and the check measures the distance from the player's unit to it. With
///     no such point the objective fails at the pick-up. The cargo goes down with the unit, whose loss ends the contract.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(InteractableEvent), nameof(InteractableEvent.OnInteract))]
[RequiresMember(typeof(InteractableEvent), nameof(InteractableEvent._prompt))]
[RequiresMember(typeof(InteractableEvent), nameof(InteractableEvent._localizedPrompt))]
internal sealed class RecoverTarget : PlacedTarget
{
    // The layer of the game's interactables, the one Interactor._interactableMask selects.
    private const int InteractableLayer = 12;

    // How far around the cargo the player's interaction point picks it up.
    private const float PickUpRadius = 4f;

    private GameObject _cargo = null!;
    private bool _carried;

    /// <inheritdoc />
    public override void Setup(Contract contract, ContractObjective objective, ObjectiveTypeData type, GameObject objects)
    {
        base.Setup(contract, objective, type, objects);
        _cargo = new GameObject("Cargo") { layer = InteractableLayer };
        _cargo.transform.SetParent(objects.transform, false);
        var trigger = _cargo.AddComponent<CircleCollider2D>();
        trigger.radius = PickUpRadius;
        trigger.isTrigger = true;
        var interactable = _cargo.AddComponent<InteractableEvent>();
        interactable._prompt = objective.Label;
        interactable._localizedPrompt = null;
        interactable.OnInteract ??= new UnityEvent();
        interactable.OnInteract.AddListener(PickUp);
    }

    /// <inheritdoc />
    protected override ObjectiveInput Input(Vector2? player) =>
        new(Time.deltaTime, _carried && player is { } position ? Vector2.Distance(position, Objects.transform.position) : null) { Carried = _carried };

    /// <inheritdoc />
    protected override void Placed(Vector3 place)
    {
        var others = Physics2D.OverlapCircleAll(place, PickUpRadius, 1 << InteractableLayer).Where(c => c.gameObject != _cargo).ToList();
        if (others.Count > 0)
            MercHavocPlugin.Log.Warn($"Objective '{Objective.Id}': the cargo overlaps interactable(s) {string.Join(", ", others.Select(c => c.name))}; " +
                                     "the interact key may pick another");
    }

    // Picks the delivery point first and only then takes the cargo aboard, so a pick-up never delivers it on the spot. When
    // there is no delivery point beyond the delivery radius of the cargo, or picking one throws, the objective fails.
    private void PickUp()
    {
        if (_carried || TargetCompleted || TargetFailed)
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
            _cargo.SetActive(false);
            _carried = true;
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
        _cargo.SetActive(false);
        OnTargetFailed();
    }
}
