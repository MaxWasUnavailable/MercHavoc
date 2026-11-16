using System;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The contract content shipped as data (<see cref="FileName" />, the briefings in <see cref="BriefingsFileName" /> and
///     the enemy forces in <see cref="ForcesFileName" /> next to the plugin, read once at startup).
/// </summary>
internal static class ContractRules
{
    /// <summary>The contract content file's name.</summary>
    public const string FileName = "contracts.json";

    /// <summary>The briefing content file's name.</summary>
    public const string BriefingsFileName = "briefings.json";

    /// <summary>The force content file's name.</summary>
    public const string ForcesFileName = "forces.json";

    /// <summary>The contract content, or null if the file couldn't be loaded.</summary>
    public static ContractContent? Content { get; private set; }

    /// <summary>The briefing content, or null if it or the contract content couldn't be loaded.</summary>
    public static BriefingContent? Briefings { get; private set; }

    /// <summary>The force content, or null if it or the contract content couldn't be loaded; contracts then field no force.</summary>
    public static ForceContent? Forces { get; private set; }

    internal static void Initialize(ILogger logger, string folder)
    {
        if (Read(logger, Path.Combine(folder, FileName)) is not { } json)
        {
            logger.Error("No contracts are offered");
            return;
        }

        var file = ContractFile.Parse(json);
        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        Content = file.Content;
        if (Content == null)
        {
            logger.Error($"{FileName} has problems; no contracts are offered");
            return;
        }

        logger.Info($"Loaded contract content: {Content.Templates.Count} template(s), {Content.Employers.Count} employer(s), " +
                    $"{Content.Factions.Count} faction(s)");
        LoadBriefings(logger, Path.Combine(folder, BriefingsFileName), Content);
        LoadForces(logger, Path.Combine(folder, ForcesFileName), Content);
    }

    private static void LoadForces(ILogger logger, string path, ContractContent content)
    {
        if (Read(logger, path) is not { } json)
        {
            logger.Error("Contracts field no forces");
            return;
        }

        var file = ForceFile.Parse(json, content);
        foreach (var error in file.Errors)
            logger.Error($"{ForcesFileName}: {error}");
        Forces = file.Content;
        if (Forces == null)
            logger.Error($"{ForcesFileName} has problems; contracts field no forces");
        else
            logger.Info($"Loaded force content: {Forces.Forces.Count} force(s), {Forces.Lances.Count} lance(s)");
    }

    private static void LoadBriefings(ILogger logger, string path, ContractContent content)
    {
        if (Read(logger, path) is not { } json)
        {
            logger.Error("Contracts have no briefings");
            return;
        }

        var file = BriefingFile.Parse(json, content);
        foreach (var error in file.Errors)
            logger.Error($"{BriefingsFileName}: {error}");
        Briefings = file.Content;
        if (Briefings == null)
            logger.Error($"{BriefingsFileName} has problems; contracts have no briefings");
        else
            logger.Info($"Loaded briefing content: {Briefings.Parts.Count} part(s), {Briefings.Parts.Sum(p => p.Lines.Count)} line(s)");
    }

    private static string? Read(ILogger logger, string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read {path}: {e.Message}");
            return null;
        }
    }
}
