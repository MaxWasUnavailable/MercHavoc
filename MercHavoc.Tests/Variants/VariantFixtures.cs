using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Variants;

/// <summary>The shipped variant files.</summary>
internal static class VariantFixtures
{
    /// <summary>The shipped variant files as (name, JSON) pairs, by name.</summary>
    public static IReadOnlyList<(string Source, string Json)> ShippedFiles() =>
        Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "variants"), "*.json")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
            .ToList();

    /// <summary>The book of the shipped variant files.</summary>
    public static VariantBook ShippedBook() => VariantBook.Parse(ShippedFiles());
}
