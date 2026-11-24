using System.Linq;
using MercHavoc.Common.Requirements;
using UnityEngine;
using UnityEngine.Events;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     A spot the player's unit interacts with: an <c>InteractableEvent</c> with a trigger collider on the interactables'
///     layer, so the player's <c>Interactor</c> selects it within reach, the HUD shows its prompt (<c>HudPromptHandler</c>)
///     and the interact key (<c>PlayerInputController.OnInteract</c>) uses it.
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(InteractableEvent), nameof(InteractableEvent.OnInteract))]
[RequiresMember(typeof(InteractableEvent), nameof(InteractableEvent._prompt))]
[RequiresMember(typeof(InteractableEvent), nameof(InteractableEvent._localizedPrompt))]
internal sealed class InteractionSpot
{
    // The layer of the game's interactables, the one Interactor._interactableMask selects.
    private const int InteractableLayer = 12;

    // How far around the spot the player's interaction point reaches it.
    private const float Reach = 4f;

    private readonly InteractableEvent _interactable;

    /// <summary>A spot named <paramref name="name" /> at <paramref name="parent" />, with <paramref name="used" /> run on each use.</summary>
    public InteractionSpot(Transform parent, string name, string prompt, UnityAction used)
    {
        Object = new GameObject(name) { layer = InteractableLayer };
        Object.transform.SetParent(parent, false);
        var trigger = Object.AddComponent<CircleCollider2D>();
        trigger.radius = Reach;
        trigger.isTrigger = true;
        _interactable = Object.AddComponent<InteractableEvent>();
        _interactable._localizedPrompt = null;
        _interactable.OnInteract ??= new UnityEvent();
        _interactable.OnInteract.AddListener(used);
        Prompt = prompt;
    }

    /// <summary>The spot's object; the spot can be used while it is active.</summary>
    public GameObject Object { get; }

    /// <summary>The prompt the HUD shows within reach.</summary>
    public string Prompt
    {
        set => _interactable._prompt = value;
    }

    /// <summary>Where the spot is.</summary>
    public Vector2 Position => Object.transform.position;

    /// <summary>Warns for objective <paramref name="objectiveId" /> when other interactables are within the spot's reach.</summary>
    public void WarnOfOthers(string objectiveId)
    {
        var others = Physics2D.OverlapCircleAll(Position, Reach, 1 << InteractableLayer).Where(c => c.gameObject != Object).ToList();
        if (others.Count > 0)
            MercHavocPlugin.Log.Warn($"Objective '{objectiveId}': {Object.name} overlaps interactable(s) {string.Join(", ", others.Select(c => c.name))}; " +
                                     "the interact key may pick another");
    }
}
