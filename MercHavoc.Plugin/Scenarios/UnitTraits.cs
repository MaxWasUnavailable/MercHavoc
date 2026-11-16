using System;
using System.IO;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Traits;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The traits shipped as content (<see cref="FileName" /> next to the plugin, read once at startup). Traits with
///     problems are left out, with the problems logged, so variants that name them fail their check.
/// </summary>
internal static class UnitTraits
{
    /// <summary>The trait content file's name.</summary>
    public const string FileName = "traits.json";

    /// <summary>The well-formed traits; empty if the file couldn't be read.</summary>
    public static TraitBook Book { get; private set; } = TraitBook.Empty;

    internal static void Initialize(ILogger logger, string path)
    {
        try
        {
            Book = TraitBook.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the traits from {path}: {e.Message}; variants with traits aren't offered");
            return;
        }

        foreach (var error in Book.Errors)
            logger.Error($"{FileName}: {error}");
        logger.Info($"Loaded {Book.All.Count} trait(s)");
    }
}
