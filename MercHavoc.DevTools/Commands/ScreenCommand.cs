using System.Collections.Generic;
using MercHavoc.Common.Commands;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class ScreenCommand : ICommand
{
    public string Name => "screen";

    public string Usage => "[<width> <height>]";

    public string Description =>
        "Shows the screen's resolution and mode, or sets the resolution for this session in the current mode. The game's display " +
        "setting is untouched and applies again on the next start.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
            return $"{Screen.width}x{Screen.height} {Screen.fullScreenMode}";
        if (args.Count != 2 || !int.TryParse(args[0], out var width) || !int.TryParse(args[1], out var height) || width < 320 || height < 240)
            throw new CommandException($"Usage: screen {Usage}");

        Screen.SetResolution(width, height, Screen.fullScreenMode);
        return $"Resolution set to {width}x{height} {Screen.fullScreenMode} from the next frame";
    }
}
