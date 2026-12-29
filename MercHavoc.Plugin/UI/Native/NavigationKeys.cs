using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Moves the focus between linked controls with the arrow keys, which the game's menus leave unbound; the gamepad's
///     navigation stick moves it by itself once a control has it.
/// </summary>
internal static class NavigationKeys
{
    /// <summary>
    ///     Passes this frame's arrow key on to the control under <paramref name="root" /> with the focus. Without one there, an
    ///     arrow key, or the stick while nothing has the focus, runs <paramref name="focus" />, which gives it to one.
    /// </summary>
    public static void Drive(Transform root, Action focus)
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
            return;

        var control = eventSystem.currentSelectedGameObject;
        // A menu that closed leaves its button selected; a hidden control doesn't hold the focus.
        if (control != null && !control.activeInHierarchy)
            control = null;
        var arrow = Arrow(Keyboard.current);
        if (control != null && control.transform.IsChildOf(root))
        {
            if (arrow is { } direction)
                ExecuteEvents.Execute(control, new AxisEventData(eventSystem) { moveDir = direction }, ExecuteEvents.moveHandler);
        }
        else if (arrow != null || (control == null && StickMoved(eventSystem)))
        {
            focus();
        }
    }

    /// <summary>Takes the focus from a control under <paramref name="root" />, so Submit doesn't press it while something covers it.</summary>
    public static void Release(Transform root)
    {
        var eventSystem = EventSystem.current;
        if (eventSystem != null && eventSystem.currentSelectedGameObject != null && eventSystem.currentSelectedGameObject.transform.IsChildOf(root))
            eventSystem.SetSelectedGameObject(null);
    }

    /// <summary>Sets where the focus goes from <paramref name="control" />; a direction without a control keeps it.</summary>
    public static void Link(Selectable control, Selectable? up = null, Selectable? down = null, Selectable? left = null, Selectable? right = null) =>
        control.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right };

    private static bool StickMoved(EventSystem eventSystem) =>
        eventSystem.currentInputModule is InputSystemUIInputModule module && module.move != null && module.move.action.WasPressedThisFrame();

    private static MoveDirection? Arrow(Keyboard? keyboard)
    {
        if (keyboard == null)
            return null;
        if (keyboard.upArrowKey.wasPressedThisFrame)
            return MoveDirection.Up;
        if (keyboard.downArrowKey.wasPressedThisFrame)
            return MoveDirection.Down;
        if (keyboard.leftArrowKey.wasPressedThisFrame)
            return MoveDirection.Left;
        return keyboard.rightArrowKey.wasPressedThisFrame ? MoveDirection.Right : null;
    }
}
