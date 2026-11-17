using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Variants;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The variants shipped as content: every <c>*.json</c> file in the <see cref="FolderName" /> folder next to the
///     plugin, read in file-name order once at startup. Their item references are checked against the loaded game items,
///     and their traits against <see cref="UnitTraits" />, when they are first used; variants with problems are left
///     out, with the problems logged. A variant that requires a mod that isn't installed is left out with an info line;
///     the book is rebuilt when the installed mods change.
/// </summary>
internal static class UnitVariants
{
    /// <summary>The variant content folder's name.</summary>
    public const string FolderName = "variants";

    private static ILogger _logger = null!;
    private static VariantBook _parsed = VariantBook.Empty;
    private static VariantBook? _checked;

    internal static void Initialize(ILogger logger, string folder)
    {
        _logger = logger;
        ModRefresh.Refreshed += () => _checked = null;
        List<(string, string)> files;
        try
        {
            files = Directory.GetFiles(folder, "*.json")
                .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                .Select(path => (Path.GetFileName(path), File.ReadAllText(path)))
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the variants from {folder}: {e.Message}");
            return;
        }

        _parsed = VariantBook.Parse(files);
        foreach (var error in _parsed.Errors)
            logger.Error($"{FolderName}: {error}");
        logger.Info($"Loaded {_parsed.All.Count} variant(s) from {files.Count} file(s)");
    }

    /// <summary>The well-formed variants of the content files, before their item references are checked.</summary>
    public static VariantBook Parsed => _parsed;

    /// <summary>
    ///     The variants of the content files whose item references match the loaded game items, with the generated stock
    ///     variants of the modded chassis they don't cover when <see cref="ModdedUnits" /> are on. The check runs once the
    ///     game's items are loaded (from the title screen on); before that, no variant is available.
    /// </summary>
    public static VariantBook Current => ModdedUnits.Extend(Explicit);

    /// <summary>The variants of the content files alone, checked against the loaded game items.</summary>
    public static VariantBook Explicit
    {
        get
        {
            ModRefresh.Poll();
            if (_checked != null)
                return _checked;
            var content = GameContent.Catalog();
            if (content.Count == 0)
                return VariantBook.Empty;

            _checked = _parsed.Checked(content, UnitTraits.Book);
            foreach (var error in _checked.Errors)
                _logger.Error($"{FolderName}: {error}");
            foreach (var note in _checked.Notes)
                _logger.Info($"{FolderName}: {note}");
            return _checked;
        }
    }
}
