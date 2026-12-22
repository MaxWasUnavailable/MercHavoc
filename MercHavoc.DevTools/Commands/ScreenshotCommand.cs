using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using MercHavoc.Common.Commands;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class ScreenshotCommand : ICommand
{
    private const int MaxFrames = 120;

    public string Name => "screenshot";

    public string Usage => "[name] [frames]";

    public string Description =>
        $"Saves a PNG to BepInEx/config/MercHavoc/screenshots/ at the end of the frame, or one of each of the next frames (up to {MaxFrames}), numbered <name>-00 on.";

    public string Execute(IReadOnlyList<string> args)
    {
        var name = args.Count > 0 ? args[0] : DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new CommandException($"Invalid file name '{name}'");
        var frames = 1;
        if (args.Count > 1 && (!int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out frames) || frames is < 1 or > MaxFrames))
            throw new CommandException($"Usage: {Name} {Usage}");

        Directory.CreateDirectory(DevToolsPaths.ScreenshotDirectory);
        if (frames > 1)
            CommandChannel.Instance.StartCoroutine(Capture(name, frames));
        else
            ScreenCapture.CaptureScreenshot(PathOf(name));
        return $"Capturing {PathOf(name)}{(frames > 1 ? $", {frames} frames" : "")}";
    }

    private static IEnumerator Capture(string name, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            ScreenCapture.CaptureScreenshot(PathOf($"{name}-{frame:00}"));
            yield return null;
        }
    }

    private static string PathOf(string name) => Path.Combine(DevToolsPaths.ScreenshotDirectory, $"{name}.png");
}
