using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class GuiCommand : ICommand
{
    public string Name => "gui";

    public string Usage => "list | click <label> [n]";

    public string Description =>
        "Lists the MercHavoc IMGUI buttons drawn last frame (label and its index among buttons with that label), " +
        "or presses the nth one (default 0) with that label, or starting with it if none matches exactly. " +
        "The press happens on the next frame; ui covers the game's own buttons.";

    public string Execute(IReadOnlyList<string> args)
    {
        var frame = Time.frameCount;
        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "")
        {
            case "list":
                var buttons = SyntheticClicks.Snapshot(frame);
                if (buttons.Count == 0)
                    return "No IMGUI buttons drawn";
                var seen = new Dictionary<string, int>();
                return string.Join("\n", buttons.Select(b =>
                {
                    var key = b.Label.ToLowerInvariant();
                    var n = seen.TryGetValue(key, out var count) ? count : 0;
                    seen[key] = n + 1;
                    return $"{b.Label} [{n}]{(b.Interactable ? "" : " (disabled)")}";
                }));
            case "click":
                var index = 0;
                var label = args.Skip(1).ToList();
                if (label.Count > 1 && int.TryParse(label[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                {
                    index = n;
                    label.RemoveAt(label.Count - 1);
                }

                if (label.Count == 0)
                    throw new CommandException($"Usage: {Name} {Usage}");
                try
                {
                    return $"Queued a press of '{SyntheticClicks.Queue(frame, string.Join(" ", label), index)}'";
                }
                catch (InvalidOperationException e)
                {
                    throw new CommandException(e.Message);
                }
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }
}
