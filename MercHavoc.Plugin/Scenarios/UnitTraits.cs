using System;
using System.Collections.Generic;
using System.IO;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Traits;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The traits shipped as content: every <c>*.json</c> file in the <see cref="FolderName" /> folder next to the
///     plugin, one file per target, read in file-name order once at startup. Traits with problems are left out, with the
///     problems logged, so variants that name them fail their check.
/// </summary>
internal static class UnitTraits
{
    /// <summary>The trait content folder's name.</summary>
    public const string FolderName = "traits";

    /// <summary>The well-formed traits; empty if the files couldn't be read.</summary>
    public static TraitBook Book { get; private set; } = TraitBook.Empty;

    internal static void Initialize(ILogger logger, string folder)
    {
        IReadOnlyList<(string, string)> files;
        try
        {
            files = ContentFolder.Read(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the traits from {folder}: {e.Message}; variants with traits aren't offered");
            return;
        }

        Book = TraitBook.Parse(files);
        foreach (var error in Book.Errors)
            logger.Error($"{FolderName}: {error}");
        logger.Info($"Loaded {Book.All.Count} trait(s) from {files.Count} file(s)");
    }
}
