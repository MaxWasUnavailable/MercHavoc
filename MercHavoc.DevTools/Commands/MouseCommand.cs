using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using MercHavoc.Common.Commands;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MercHavoc.DevTools.Commands;

internal sealed class MouseCommand : ICommand
{
    public string Name => "mouse";

    private static Coroutine? _holding;

    public string Usage => "<x> <y> [left|right] [frames]";

    public string Description =>
        "Puts the mouse pointer at a part of the screen's width and height, from its top left (0 to 1), through the Input System, as the " +
        "physical mouse would, and holds a button there for a number of frames (default 3). The pointer stays there. A second call while a button is held takes over from it, which drags. The system's pointer isn't touched.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (args.Count < 2 || !Part(args[0], out var x) || !Part(args[1], out var y))
            throw new CommandException($"Usage: {Name} {Usage}");
        MouseButton? button = args.Count < 3 ? null
            : args[2].ToLowerInvariant() switch
            {
                "left" => MouseButton.Left,
                "right" => MouseButton.Right,
                _ => throw new CommandException($"Usage: {Name} {Usage}")
            };
        var frames = args.Count > 3 && int.TryParse(args[3], out var n) && n > 0 ? n : 3;
        var mouse = Mouse.current ?? throw new CommandException("No mouse");
        // The Input System disables the mouse while the game is unfocused.
        if (!mouse.enabled)
            InputSystem.EnableDevice(mouse);
        var at = new Vector2(x * Screen.width, (1 - y) * Screen.height);
        var drags = _holding != null && button != null;
        if (_holding != null)
            CommandChannel.Instance.StopCoroutine(_holding);
        _holding = null;
        if (!drags)
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
        if (button is not { } held)
            return $"Pointer at {at.x:0},{at.y:0}";
        _holding = CommandChannel.Instance.StartCoroutine(Hold(mouse, at, held, frames));
        return $"Holding the {held} button at {at.x:0},{at.y:0} for {frames} frames";
    }

    private static bool Part(string text, out float part) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out part) && part is >= 0 and <= 1;

    private static IEnumerator Hold(Mouse mouse, Vector2 at, MouseButton button, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(button));
            yield return null;
        }

        InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
        _holding = null;
    }
}
