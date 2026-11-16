using System;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Damage.Core;

namespace MercHavoc.Damage;

/// <summary>The section maps shipped as content (<see cref="FileName" /> next to the plugin, read once at startup).</summary>
internal static class SectionMaps
{
    /// <summary>The section map content file's name.</summary>
    public const string FileName = "sections.json";

    /// <summary>The well-formed chassis of the content file; empty if it couldn't be read.</summary>
    public static SectionMap Map { get; private set; } = SectionMap.Empty;

    internal static void Load(ILogger logger, string path)
    {
        SectionMapFile file;
        try
        {
            file = SectionMapFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the section maps from {path}: {e.Message}; every chassis uses arm discovery");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        Map = file.Map;
        logger.Info($"Loaded section maps for {Map.Chassis.Count()} chassis; other chassis use arm discovery");
    }
}
