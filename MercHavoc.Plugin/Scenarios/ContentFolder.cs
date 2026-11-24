using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>Reads content folders, whose every file of a pattern is read.</summary>
internal static class ContentFolder
{
    /// <summary>
    ///     The files of <paramref name="pattern" /> in <paramref name="folder" /> as (name, text) pairs, in file-name order; null,
    ///     with an error naming <paramref name="what" /> logged, if they can't be read.
    /// </summary>
    public static IReadOnlyList<(string Source, string Text)>? Read(string folder, string what, ILogger logger, string pattern = "*.json")
    {
        try
        {
            return Directory.GetFiles(folder, pattern)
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
