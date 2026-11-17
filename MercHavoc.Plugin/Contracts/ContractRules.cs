using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The contract content shipped as data next to the plugin, read once at startup: the factions in
///     <see cref="FactionsFolderName" />, the templates in <see cref="FileName" />, the briefings in
///     <see cref="BriefingsFileName" />, the hand-written enemy forces in <see cref="ForcesFileName" /> and the force
///     recipes in <see cref="RecipesFileName" />.
/// </summary>
internal static class ContractRules
{
    /// <summary>The contract content file's name.</summary>
    public const string FileName = "contracts.json";

    /// <summary>The briefing content file's name.</summary>
    public const string BriefingsFileName = "briefings.json";

    /// <summary>The force content file's name.</summary>
    public const string ForcesFileName = "forces.json";

    /// <summary>The force recipe file's name.</summary>
    public const string RecipesFileName = "force-recipes.json";

    /// <summary>The faction folder's name; every <c>*.json</c> file in it is a faction.</summary>
    public const string FactionsFolderName = "factions";

    /// <summary>The contract content, or null if the file couldn't be loaded.</summary>
    public static ContractContent? Content { get; private set; }

    /// <summary>The briefing content, or null if it or the contract content couldn't be loaded.</summary>
    public static BriefingContent? Briefings { get; private set; }

    /// <summary>The force content, or null if it or the contract content couldn't be loaded; contracts then field no force.</summary>
    public static ForceContent? Forces { get; private set; }

    /// <summary>The force recipes, or null if they or the contract content couldn't be loaded; contracts then generate no force.</summary>
    public static ForceRecipes? Recipes { get; private set; }

    internal static void Initialize(ILogger logger, string folder)
    {
        if (LoadFactions(logger, Path.Combine(folder, FactionsFolderName)) is not { } factions || Read(logger, Path.Combine(folder, FileName)) is not { } json)
        {
            logger.Error("No contracts are offered");
            return;
        }

        var file = ContractFile.Parse(json, factions);
        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        Content = file.Content;
        if (Content == null)
        {
            logger.Error($"{FileName} has problems; no contracts are offered");
            return;
        }

        logger.Info($"Loaded contract content: {Content.Templates.Count} template(s), {Content.Factions.Count} faction(s), " +
                    $"{Content.Employers.Count} of them employer(s), {Content.Factions.Sum(f => f.Units.Count)} catalogue unit(s)");
        LoadBriefings(logger, Path.Combine(folder, BriefingsFileName), Content);
        LoadForces(logger, Path.Combine(folder, ForcesFileName), Content);
        LoadRecipes(logger, Path.Combine(folder, RecipesFileName), Content);
    }

    private static IReadOnlyList<Faction>? LoadFactions(ILogger logger, string folder)
    {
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
            logger.Error($"Could not read the factions from {folder}: {e.Message}");
            return null;
        }

        var file = FactionFile.Parse(files, UnitVariants.Parsed.All.Select(variant => variant.Id).ToList());
        foreach (var error in file.Errors)
            logger.Error($"{FactionsFolderName}: {error}");
        return file.Factions;
    }

    private static void LoadRecipes(ILogger logger, string path, ContractContent content)
    {
        if (Read(logger, path) is not { } json)
        {
            logger.Error("Contracts generate no forces");
            return;
        }

        var file = ForceRecipeFile.Parse(json, content);
        foreach (var error in file.Errors)
            logger.Error($"{RecipesFileName}: {error}");
        Recipes = file.Content;
        if (Recipes == null)
            logger.Error($"{RecipesFileName} has problems; contracts generate no forces");
        else
            logger.Info($"Loaded force recipes: {Recipes.Recipes.Count} recipe(s), {Recipes.Patterns.Count} squad pattern(s)");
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
            logger.Info($"Loaded force content: {Forces.Forces.Count} force(s), {Forces.Squads.Count} squad(s)");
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
