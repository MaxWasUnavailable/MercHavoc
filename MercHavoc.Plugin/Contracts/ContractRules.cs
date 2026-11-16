using System;
using System.IO;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The contract content shipped as data (<see cref="FileName" /> next to the plugin, read once at startup).</summary>
internal static class ContractRules
{
    /// <summary>The contract content file's name.</summary>
    public const string FileName = "contracts.json";

    /// <summary>The contract content, or null if the file couldn't be loaded.</summary>
    public static ContractContent? Content { get; private set; }

    internal static void Initialize(ILogger logger, string path)
    {
        ContractFile file;
        try
        {
            file = ContractFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the contract content from {path}: {e.Message}; no contracts are offered");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        Content = file.Content;
        if (Content == null)
            logger.Error($"{FileName} has problems; no contracts are offered");
        else
            logger.Info($"Loaded contract content: {Content.Templates.Count} template(s), {Content.Employers.Count} employer(s), " +
                        $"{Content.Factions.Count} faction(s)");
    }
}
