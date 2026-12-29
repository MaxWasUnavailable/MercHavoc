using System;
using MercHavoc.Core.Pilots;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Deployment;

/// <summary>
///     The pointer on a squad selection card, a roster unit, a slot's unit or seat, or a pilot in the list: a unit or pilot
///     that can be dragged follows the pointer as a faded copy of its picture, its <see cref="HoverCard" /> hidden. Released over a slot (a card of this kind with a
///     <see cref="Slot" />), the drop goes to the screen; released anywhere else, the drag is cancelled. Once a drag begins
///     the card's button isn't clicked, wherever the pointer is let go. A copy of the picture takes no raycasts, so the
///     slot under the pointer receives the release.
/// </summary>
internal sealed class UnitDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const float GhostSize = 96f;
    private const float GhostAlpha = 0.75f;

    private SquadSelectionScreen _screen = null!;
    private RectTransform? _ghost;

    /// <summary>The slot this card belongs to, or null for a roster unit and a pilot in the list.</summary>
    public int? Slot { get; private set; }

    /// <summary>What this card drags, or null when it can't be dragged (an empty slot, a unit that can't deploy).</summary>
    public DragSource? Source { get; private set; }

    /// <summary>The unit on this card, or null for an empty slot, a seat and a pilot.</summary>
    public int? UnitId { get; private set; }

    /// <summary>Makes <paramref name="card" /> a squad selection card of <paramref name="screen" />.</summary>
    public static UnitDrag Attach(GameObject card, SquadSelectionScreen screen, int? unitId, int? slot, DragSource? source)
    {
        var drag = card.AddComponent<UnitDrag>();
        drag._screen = screen;
        drag.UnitId = unitId;
        drag.Slot = slot;
        drag.Source = source;
        return drag;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (Source == null)
        {
            eventData.pointerDrag = null;
            return;
        }

        // A seat and a pilot's row are buttons themselves, so letting go over them would also click them.
        eventData.eligibleForClick = false;
        HoverCard.Hide();
        _ghost = Ghost();
        Follow(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_ghost != null)
            Follow(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        DestroyGhost();
        if (Source == null)
            return;
        var target = eventData.pointerCurrentRaycast.gameObject;
        var card = target == null ? null : target.GetComponentInParent<UnitDrag>();
        _screen.Drop(Source, card == null ? null : card.Slot);
    }

    private void OnDestroy() => DestroyGhost();

    // A faded copy of the card's picture, under the screen's root, that takes no raycasts.
    private RectTransform Ghost()
    {
        var ghost = (RectTransform)new GameObject("MercHavoc.DragGhost", typeof(RectTransform)).transform;
        ghost.SetParent(_screen.transform, false);
        ghost.SetAsLastSibling();
        ghost.sizeDelta = new Vector2(GhostSize, GhostSize);
        ghost.pivot = new Vector2(0.5f, 0.5f);
        var face = GetComponentInChildren<PilotPicture>();
        if (face != null)
        {
            ghost.sizeDelta = new Vector2(GhostSize * PilotFace.Width / PilotFace.Height, GhostSize);
            var lines = ghost.gameObject.AddComponent<RawImage>();
            lines.texture = face.Lines;
            lines.color = new Color(1f, 1f, 1f, GhostAlpha);
            lines.raycastTarget = false;
            return ghost;
        }

        var image = ghost.gameObject.AddComponent<Image>();
        var preview = Array.Find(GetComponentsInChildren<Image>(), i => i.sprite != null && i.preserveAspect);
        image.sprite = preview == null ? null : preview.sprite;
        image.preserveAspect = true;
        image.color = new Color(1f, 1f, 1f, GhostAlpha);
        image.raycastTarget = false;
        return ghost;
    }

    private void Follow(PointerEventData eventData)
    {
        var parent = (RectTransform)_screen.transform;
        if (_ghost != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position, eventData.pressEventCamera, out var local))
            _ghost.anchoredPosition = local;
    }

    private void DestroyGhost()
    {
        if (_ghost != null)
            Destroy(_ghost.gameObject);
        _ghost = null;
    }
}
