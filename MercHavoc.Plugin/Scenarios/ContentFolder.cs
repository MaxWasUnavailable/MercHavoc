using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>Reads content folders, whose every <c>*.json</c> file is read.</summary>
internal static class ContentFolder
{
    /// <summary>
    ///     The <c>*.json</c> files in <paramref name="folder" /> as (name, JSON) pairs, in file-name order; null, with an error
    ///     naming <paramref name="what" /> logged, if they can't be read.
    /// </summary>
    public static IReadOnlyList<(string Source, string Json)>? Read(string folder, string what, ILogger logger)
    {
        try
        {
            return Directory.GetFiles(folder, "*.json")
                .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the {what} from {folder}: {e.Message}");
            return null;
        }
    }
}
