using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>Reads content folders, whose every <c>*.json</c> file is read.</summary>
internal static class ContentFolder
{
    /// <summary>The <c>*.json</c> files in <paramref name="folder" /> as (name, JSON) pairs, in file-name order.</summary>
    public static IReadOnlyList<(string Source, string Json)> Read(string folder) =>
        Directory.GetFiles(folder, "*.json")
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();
}
