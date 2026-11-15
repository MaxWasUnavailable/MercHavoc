using System;
using System.Collections.Generic;
using System.IO;
using MercHavoc.Common.Commands;
using UnityEngine;

namespace MercHavoc.DevTools.Commands;

internal sealed class ScreenshotCommand : ICommand
{
    public string Name => "screenshot";

    public string Usage => "[name]";

    public string Description => "Saves a PNG to BepInEx/config/MercHavoc/screenshots/ at the end of the frame.";

    public string Execute(IReadOnlyList<string> args)
    {
        var name = args.Count > 0 ? args[0] : DateTime.Now.ToString("yyyyMMdd-HHmmss");
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new CommandException($"Invalid file name '{name}'");

        Directory.CreateDirectory(DevToolsPaths.ScreenshotDirectory);
        var path = Path.Combine(DevToolsPaths.ScreenshotDirectory, $"{name}.png");
        ScreenCapture.CaptureScreenshot(path);
        return $"Capturing {path}";
    }
}
