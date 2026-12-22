using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>Keeps the control under the pointer lit while the page it is on is rebuilt.</summary>
internal static class HoverState
{
    /// <summary>Whether the pointer is on something <paramref name="root" /> holds, with nothing over it; ask before clearing it.</summary>
    public static bool IsOver(Transform root) =>
        Pointer.current is { } pointer
        && EventSystem.current != null
        && EventSystem.current.currentInputModule is InputSystemUIInputModule module
        && module.GetLastRaycastResult(pointer.deviceId).gameObject is var hovered
        && hovered != null
        && hovered.transform.IsChildOf(root);

    /// <summary>
    ///     Shows the control of the newly built <paramref name="root" /> under the pointer lit from its first frame, once the
    ///     frame's layout is done. The event system finds it only on the next frame, and it would ease in from its rest
    ///     colour then.
    /// </summary>
    public static void Restore(RectTransform root)
    {
        // Raised after the canvases have laid themselves out, as they subscribed first.
        Canvas.willRenderCanvases += OnLaidOut;

        void OnLaidOut()
        {
            Canvas.willRenderCanvases -= OnLaidOut;
            if (root != null && Pointer.current is { } pointer)
                Light(root, pointer.position.ReadValue());
        }
    }

    private static void Light(RectTransform root, Vector2 position)
    {
        var control = root.GetComponentsInChildren<Selectable>().LastOrDefault(selectable =>
            selectable.transition == Selectable.Transition.ColorTint && selectable.IsInteractable() && IsUnder(selectable, position));
        if (control != null && control.targetGraphic != null)
            control.targetGraphic.CrossFadeColor(control.colors.highlightedColor * control.colors.colorMultiplier, 0f, true, true);
    }

    // Whether the position is on the control and on every viewport that clips it.
    private static bool IsUnder(Selectable control, Vector2 position)
    {
        var canvas = control.GetComponentInParent<Canvas>();
        if (canvas == null)
            return false;
        var camera = canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;
        return Contains((RectTransform)control.transform)
               && control.GetComponentsInParent<Mask>().All(mask => Contains(mask.rectTransform))
               && control.GetComponentsInParent<RectMask2D>().All(mask => Contains(mask.rectTransform));

        bool Contains(RectTransform rect) => RectTransformUtility.RectangleContainsScreenPoint(rect, position, camera);
    }
}
