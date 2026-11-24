using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Comms;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Comms;

/// <summary>
///     The comms content shipped as data next to the plugin (<see cref="CommsFile" />), read at startup and again when asked
///     to. It refers to the contract, reputation and variant content, which must be loaded first.
/// </summary>
internal static class CommsLibrary
{
    private static ILogger _logger = null!;
    private static string _folder = "";

    /// <summary>The comms content, or null if its settings or the content it refers to couldn't be loaded.</summary>
    public static CommsContent? Content { get; private set; }

    /// <summary>The problems of the files as last loaded.</summary>
    public static IReadOnlyList<string> Problems { get; private set; } = [];

    internal static void Initialize(ILogger logger, string folder)
    {
        _logger = logger;
        _folder = folder;
        Load();
    }

    /// <summary>Reads the files again and keeps what they hold; when that leaves no content, the last content stays.</summary>
    public static void Load()
    {
        var (content, problems) = Read();
        Problems = problems;
        foreach (var problem in problems)
            _logger.Error(problem);
        if (content == null)
        {
            _logger.Error(Content == null ? "Missions have no comms" : "The comms stay as they were");
            return;
        }

        Content = content;
        _logger.Info($"Loaded comms content: {content.Lines.Count} line(s), {content.Settings.Speakers.Count} speaker(s), {content.Settings.Contacts.Count} contact(s)");
    }

    /// <summary>The files' content, null if there is none, and their problems, without keeping either.</summary>
    public static (CommsContent? Content, IReadOnlyList<string> Problems) Read()
    {
        if (ContractRules.Content is not { } contracts || ContractRules.Reputation is not { } reputation)
            return (null, ["The contract content is unavailable"]);
        if (ContentFolder.Read(_folder, "comms", _logger, "*.md") is not { } lines ||
            ContentFolder.Read(_folder, "comms settings", _logger, CommsFile.SettingsFileName) is not { } settings)
            return (null, [$"{CommsFile.FolderName} could not be read; see the log"]);
        if (settings.Count == 0)
            return (null, [$"{CommsFile.FolderName}/{CommsFile.SettingsFileName} is missing"]);

        var vocabulary = new CommsVocabulary(contracts, reputation.Standing, ContractRules.Recipes, ContractRules.Forces,
            UnitVariants.Parsed.All.Select(variant => variant.ShortName).ToList());
        var file = CommsFile.Parse(lines, settings.Single().Text, vocabulary);
        return (file.Content, file.Errors);
    }
}
