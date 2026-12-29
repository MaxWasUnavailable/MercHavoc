using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Pilots;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.GameMode;

/// <summary>What the content says about pilots (<see cref="FolderName" /> next to the plugin, read once at startup).</summary>
internal static class PilotContent
{
    /// <summary>The folder of the pilot files.</summary>
    public const string FolderName = "pilots";

    /// <summary>The rules, habits, names and faces, or null if they couldn't be loaded.</summary>
    public static PilotBook? Book { get; private set; }

    internal static void Initialize(ILogger logger, string folder)
    {
        if (ContentFolder.Read(folder, "pilots", logger) is not { } files)
            return;

        var (book, errors) = PilotBook.Parse(files.ToDictionary(file => file.Source, file => file.Text));
        foreach (var error in errors)
            logger.Error($"{FolderName}/{error}");
        Book = book;
        if (book == null)
            logger.Error("The pilot files have problems; outfits find no pilots");
        else
            logger.Info($"Loaded pilots: {book.Habits.Habits.Count} habits, {book.Names.Given.Count} given and {book.Names.Family.Count} family names");
    }
}
