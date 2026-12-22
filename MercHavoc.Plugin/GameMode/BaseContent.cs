using System;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Bases;

namespace MercHavoc.Plugin.GameMode;

/// <summary>The sections of the outfit's base shipped as content (<see cref="FileName" /> next to the plugin, read once at startup).</summary>
internal static class BaseContent
{
    /// <summary>The base content file's name.</summary>
    public const string FileName = "base.json";

    private const string Consequence = "outfits field one unit and have one berth";

    /// <summary>The sections and their entries; none if the file couldn't be loaded.</summary>
    public static BaseCatalog Catalog { get; private set; } = BaseCatalog.Empty;

    /// <summary>The name of the section <paramref name="id" /> for the player, or its id if the content doesn't have it.</summary>
    public static string Label(string id) => Catalog.Section(id)?.Label ?? id;

    internal static void Initialize(ILogger logger, string path)
    {
        BaseFile file;
        try
        {
            file = BaseFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the base from {path}: {e.Message}; {Consequence}");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        if (file.Catalog == null)
        {
            logger.Error($"{FileName} has problems; {Consequence}");
            return;
        }

        Catalog = file.Catalog;
        logger.Info($"Loaded the base: {string.Join(", ", Catalog.Sections.Select(section => $"{section.Id} ({section.Entries.Count})"))}");
    }
}
