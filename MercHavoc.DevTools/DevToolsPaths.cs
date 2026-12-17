using System.IO;
using BepInEx;

namespace MercHavoc.DevTools;

/// <summary>Files of the debug command channel, under <c>BepInEx/config/MercHavoc/</c>.</summary>
internal static class DevToolsPaths
{
    public static string Root { get; } = Path.Combine(Paths.ConfigPath, "MercHavoc");

    /// <summary>Commands to run, one per line; the channel takes the file and deletes it.</summary>
    public static string CommandFile { get; } = Path.Combine(Root, "commands.txt");

    /// <summary>Commands and their results for the current game session; reset when the channel starts.</summary>
    public static string ResponseFile { get; } = Path.Combine(Root, "responses.txt");

    public static string ScreenshotDirectory { get; } = Path.Combine(Root, "screenshots");

    public static string DumpDirectory { get; } = Path.Combine(Root, "dumps");

    /// <summary>The results of the profile windows, one JSON file per window label.</summary>
    public static string ProfileDirectory { get; } = Path.Combine(Root, "profile");
}
