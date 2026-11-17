using System;
using System.Collections;
using System.Collections.Generic;
using MercHavoc.Common.Commands;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MercHavoc.DevTools.Commands;

internal sealed class KeyCommand : ICommand
{
    public string Name => "key";

    public string Usage => "<key> [frames]";

    public string Description =>
        "Holds a keyboard key for a number of frames (default 3) through the Input System, as the physical key would. " +
        "Keys are the Input System's names, by their position on a US layout (z, leftArrow, digit1); the result shows the name the active layout gives it.";

    public string Execute(IReadOnlyList<string> args)
    {
        // Enum.TryParse also takes numbers; a key is named.
        if (args.Count < 1 || int.TryParse(args[0], out _) || !Enum.TryParse<Key>(args[0], true, out var key) || key == Key.None)
            throw new CommandException($"Usage: {Name} {Usage}");
        var frames = args.Count > 1 && int.TryParse(args[1], out var n) && n > 0 ? n : 3;
        var keyboard = Keyboard.current ?? throw new CommandException("No keyboard");
        // The Input System disables the keyboard while the game is unfocused.
        if (!keyboard.enabled)
            InputSystem.EnableDevice(keyboard);
        CommandChannel.Instance.StartCoroutine(Hold(keyboard, key, frames));
        return $"Holding {key} ('{keyboard[key].displayName}') for {frames} frames";
    }

    private static IEnumerator Hold(Keyboard keyboard, Key key, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
        }

        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    }
}
