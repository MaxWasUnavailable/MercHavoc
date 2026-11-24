using System;
using System.IO;
using BepInEx.Configuration;
using MercHavoc.Common.Logging;

namespace MercHavoc.ModMenu.Model;

/// <summary>Changing a config entry so that a change that fails leaves its value as it was.</summary>
internal static class EntryChange
{
    /// <summary>Sets <paramref name="entry" /> to <paramref name="value" />; returns why it can't, or null.</summary>
    public static string? Apply(ConfigEntryBase entry, object? value, ILogger logger)
    {
        var before = entry.BoxedValue;
        try
        {
            entry.BoxedValue = value;
            return null;
        }
        catch (Exception e)
        {
            logger.Error($"Could not set [{entry.Definition.Section}] {entry.Definition.Key} in {Path.GetFileName(entry.ConfigFile.ConfigFilePath)}", e);
            Restore(entry, before);
            return e is IOException or UnauthorizedAccessException ? "Couldn't save; see the log" : "Couldn't set; see the log";
        }
    }

    // BepInEx sets a value before it saves the file, so the value is back even when saving it fails again.
    private static void Restore(ConfigEntryBase entry, object? before)
    {
        try
        {
            entry.BoxedValue = before;
        }
        catch (Exception)
        {
            // Logged with the change.
        }
    }
}
