using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MercHavoc.Tests.Items;

/// <summary>The shipped item variant and trait files.</summary>
internal static class ItemVariantFixtures
{
    /// <summary>The shipped files of the content folder <paramref name="folder" /> as (name, JSON) pairs, by name.</summary>
    public static IReadOnlyList<(string Source, string Json)> ShippedFiles(string folder) =>
        Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", folder), "*.json")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();
}
