using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MercHavoc.Common.Gui;

/// <summary>
///     Reports a slider's moves, by keys or a gamepad as well, at the end of their frame or once the pointer lets go: the
///     slider's value listener calls <see cref="Mark" />, and <see cref="Moved" /> runs then.
/// </summary>
public sealed class SliderMoves : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    private bool _held;
    private bool _due;

    /// <summary>What runs once the slider has moved.</summary>
    public Action Moved { get; set; } = null!;

    /// <summary>Notes that the slider moved.</summary>
    public void Mark() => _due = true;

    public void OnPointerDown(PointerEventData eventData) => _held = true;

    public void OnPointerUp(PointerEventData eventData) => _held = false;

    private void LateUpdate()
    {
        if (!_due || _held)
            return;
        _due = false;
        Moved();
    }
}
