using MercHavoc.Common.Logging;
using MercHavoc.Core.Items;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The item variants shipped as content: every <c>*.json</c> file in the <see cref="FolderName" /> folder next to the
///     plugin, read in file-name order once at startup. Item variants with problems are left out, with the problems logged.
/// </summary>
internal static class ItemVariantContent
{
    /// <summary>The item variant content folder's name.</summary>
    public const string FolderName = "item-variants";

    /// <summary>The well-formed item variants, before they are checked against the game's items (<see cref="Items.ItemVariants" />); empty if the files couldn't be read.</summary>
    public static ItemVariantBook Parsed { get; private set; } = ItemVariantBook.Empty;

    internal static void Initialize(ILogger logger, string folder)
    {
        if (ContentFolder.Read(folder, "item variants", logger) is not { } files)
            return;

        Parsed = ItemVariantBook.Parse(files);
        foreach (var error in Parsed.Errors)
            logger.Error($"{FolderName}: {error}");
        logger.Info($"Loaded {Parsed.All.Count} item variant(s) from {files.Count} file(s)");
    }
}
