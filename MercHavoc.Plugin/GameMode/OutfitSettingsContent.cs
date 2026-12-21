using System;
using System.IO;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Plugin.GameMode;

/// <summary>The outfit settings shipped as content (<see cref="FileName" /> next to the plugin, read once at startup).</summary>
internal static class OutfitSettingsContent
{
    /// <summary>The settings content file's name.</summary>
    public const string FileName = "settings.json";

    /// <summary>The settings outfits have; none if the file couldn't be loaded.</summary>
    public static SettingCatalog Catalog { get; private set; } = SettingCatalog.Empty;

    internal static void Initialize(ILogger logger, string path)
    {
        SettingsFile file;
        try
        {
            file = SettingsFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the outfit settings from {path}: {e.Message}; outfits have no settings");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        if (file.Catalog == null)
        {
            logger.Error($"{FileName} has problems; outfits have no settings");
            return;
        }

        Catalog = file.Catalog;
        logger.Info($"Loaded {Catalog.Definitions.Count} outfit setting(s)");
    }
}
