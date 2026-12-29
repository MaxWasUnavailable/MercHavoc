using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Maps;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The contract content shipped as data next to the plugin, read once at startup: the factions in
///     <see cref="FactionsFolderName" />, the reputation in <see cref="ReputationFileName" />, the strategic map in
///     <see cref="WorldFileName" />, the lines of the war's news in <see cref="NewsFileName" />, the board, pay and enemy scaling
///     in <see cref="FileName" />, the templates in <see cref="TemplatesFolderName" /> with the word lists of
///     <see cref="WordsFileName" />, the briefings in <see cref="BriefingsFileName" />, the hand-written enemy forces in <see cref="ForcesFileName" />, the force
///     recipes in <see cref="RecipesFileName" />, the twists in <see cref="TwistsFileName" /> and the encounters in
///     <see cref="EncounterFile.FolderName" />.
/// </summary>
internal static class ContractRules
{
    /// <summary>The contract content file's name.</summary>
    public const string FileName = "contracts.json";

    /// <summary>The strategic map's file name.</summary>
    public const string WorldFileName = "world.json";

    /// <summary>The news file's name.</summary>
    public const string NewsFileName = "news.json";

    /// <summary>The template folder's name; every <c>*.json</c> file in it holds templates.</summary>
    public const string TemplatesFolderName = "contracts";

    /// <summary>The word list file's name.</summary>
    public const string WordsFileName = "words.json";

    /// <summary>The reputation content file's name.</summary>
    public const string ReputationFileName = "reputation.json";

    /// <summary>The briefing content file's name.</summary>
    public const string BriefingsFileName = "briefings.json";

    /// <summary>The force content file's name.</summary>
    public const string ForcesFileName = "forces.json";

    /// <summary>The force recipe file's name.</summary>
    public const string RecipesFileName = "force-recipes.json";

    /// <summary>The twist file's name.</summary>
    public const string TwistsFileName = "twists.json";

    /// <summary>The faction folder's name; every <c>*.json</c> file in it is a faction.</summary>
    public const string FactionsFolderName = "factions";

    /// <summary>The reputation content, or null if it or the factions couldn't be loaded; contracts are then unavailable.</summary>
    public static ReputationRules? Reputation { get; private set; }

    /// <summary>The strategic map, or null if it or the reputation content couldn't be loaded; contracts are then unavailable.</summary>
    public static World? World { get; private set; }

    /// <summary>The lines of the war's news, or null if they or the strategic map couldn't be loaded; there is then no news.</summary>
    public static NewsContent? News { get; private set; }

    /// <summary>
    ///     The contract content, with the templates that have no problems; null if its settings, the strategic map or the
    ///     reputation content couldn't be loaded.
    /// </summary>
    public static ContractContent? Content { get; private set; }

    /// <summary>The briefing content, or null if it or the contract content couldn't be loaded.</summary>
    public static BriefingContent? Briefings { get; private set; }

    /// <summary>The force content, or null if it or the contract content couldn't be loaded; contracts then field no force.</summary>
    public static ForceContent? Forces { get; private set; }

    /// <summary>The force recipes, or null if they or the contract content couldn't be loaded; contracts then generate no force.</summary>
    public static ForceRecipes? Recipes { get; private set; }

    /// <summary>The twists, without those that have problems; null if the file couldn't be read, and contracts then have none.</summary>
    public static TwistContent? Twists { get; private set; }

    /// <summary>The encounters, without those that have problems; null if the folder or the contract content couldn't be read, and none come up then.</summary>
    public static EncounterContent? Encounters { get; private set; }

    internal static void Initialize(ILogger logger, string folder)
    {
        if (LoadFactions(logger, Path.Combine(folder, FactionsFolderName)) is not { } factions ||
            LoadReputation(logger, Path.Combine(folder, ReputationFileName), factions) is not { } reputation)
        {
            logger.Error("No contracts are offered");
            return;
        }

        Reputation = reputation;
        World = LoadWorld(logger, Path.Combine(folder, WorldFileName), factions);
        News = World == null ? null : LoadNews(logger, Path.Combine(folder, NewsFileName), World);
        if (World is not { } world || Read(logger, Path.Combine(folder, FileName)) is not { } json ||
            ContentFolder.Read(Path.Combine(folder, TemplatesFolderName), "contract templates", logger) is not { } templates)
        {
            logger.Error("No contracts are offered");
            return;
        }

        var file = ContractFile.Parse((FileName, json), templates.Select(t => ($"{TemplatesFolderName}/{t.Source}", t.Text)), factions,
            LoadWords(logger, Path.Combine(folder, WordsFileName)), MapLayouts.All, world);
        foreach (var error in file.Errors)
            logger.Error(error);
        if (file.Content is not { } content)
        {
            logger.Error($"{FileName} has problems; no contracts are offered");
            return;
        }

        var problems = LoadForces(logger, Path.Combine(folder, ForcesFileName), content)
            .Concat(LoadRecipes(logger, Path.Combine(folder, RecipesFileName), content))
            .Concat(EscortTerms.UnknownVariants(content, VariantIds())).ToList();
        foreach (var problem in problems)
            logger.Error(problem.Located);
        Content = content.Without(problems);
        if (Content.Templates.Count == 0)
            logger.Error("No contract template is left; no contracts are offered");
        else if (Content.IsPartial)
            logger.Warn("The contract templates with problems are left out");
        logger.Info($"Loaded contract content: {Content.Templates.Count} template(s), {Content.Factions.Count} faction(s), " +
                    $"{Content.Employers.Count} of them employer(s), {Content.Factions.Sum(f => f.Units.Count)} catalogue unit(s)");
        LoadBriefings(logger, Path.Combine(folder, BriefingsFileName), Content);
        LoadTwists(logger, Path.Combine(folder, TwistsFileName), Content);
        CheckImports(logger, Content);
        LoadEncounters(logger, Path.Combine(folder, EncounterFile.FolderName), world, Content);
    }

    // Reports the units whose import isn't there; they are left out of boards and fielded forces.
    private static void CheckImports(ILogger logger, ContractContent content)
    {
        var units = content.Factions.SelectMany(f => f.Units.Select(u => (Where: $"{FactionsFolderName}: faction '{f.Id}': unit '{u.Id}'", u.Import)))
            .Concat((Forces?.Squads ?? []).SelectMany(s => s.Groups.Select(g => (Where: $"{ForcesFileName}: squad '{s.Id}'", Import: ForceUnit.Import(g)))));
        foreach (var (where, import) in units.Where(u => u.Import != null && !UnitImports.Available(u.Import)))
            logger.Error($"{where}: import '{import}' isn't available");
    }

    private static IReadOnlyCollection<string> VariantIds() => UnitVariants.Parsed.All.Select(variant => variant.Id).ToList();

    private static IReadOnlyList<Faction>? LoadFactions(ILogger logger, string folder)
    {
        if (ContentFolder.Read(folder, "factions", logger) is not { } files)
            return null;

        var file = FactionFile.Parse(files, VariantIds());
        foreach (var error in file.Errors)
            logger.Error($"{FactionsFolderName}: {error}");
        return file.Factions;
    }

    // The word lists; none, with the problems logged, if they couldn't be loaded.
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> LoadWords(ILogger logger, string path)
    {
        if (Read(logger, path) is not { } json)
            return new Dictionary<string, IReadOnlyList<string>>();

        var file = WordFile.Parse(json);
        foreach (var error in file.Errors)
            logger.Error($"{WordsFileName}: {error}");
        return file.Lists;
    }

    private static ReputationRules? LoadReputation(ILogger logger, string path, IReadOnlyList<Faction> factions)
    {
        if (Read(logger, path) is not { } json)
            return null;

        var file = ReputationFile.Parse(json, factions);
        foreach (var error in file.Errors)
            logger.Error($"{ReputationFileName}: {error}");
        if (file.Rules is { } rules)
            logger.Info($"Loaded reputation content: {rules.Notoriety.Ceilings.Count} ceiling(s), {rules.Standing.Bands.Count} standing band(s), " +
                        $"{factions.Count(f => f.Opposition != null)} faction(s) keeping standing as opposition");
        return file.Rules;
    }

    private static World? LoadWorld(ILogger logger, string path, IReadOnlyList<Faction> factions)
    {
        if (Read(logger, path) is not { } json)
            return null;

        var file = WorldFile.Parse(json, factions, MapLayouts.All);
        foreach (var error in file.Errors)
            logger.Error($"{WorldFileName}: {error}");
        if (file.World is { } world)
            logger.Info($"Loaded the strategic map: {world.Sectors.Count} sector(s), {world.Sectors.Sum(s => s.Places.Count)} map(s), {world.Legs.Count} leg(s)");
        return file.World;
    }

    private static NewsContent? LoadNews(ILogger logger, string path, World world)
    {
        if (Read(logger, path) is not { } json)
        {
            logger.Error("The war has no news");
            return null;
        }

        var file = NewsFile.Parse(json, world);
        foreach (var error in file.Errors)
            logger.Error($"{NewsFileName}: {error}");
        if (file.Content is { } content)
            logger.Info($"Loaded the news: {content.Lines.Sum(kind => kind.Value.Count)} line(s)");
        else
            logger.Error($"{NewsFileName} has problems; the war has no news");
        return file.Content;
    }

    // Returns the problems of templates with their recipes.
    private static IReadOnlyList<TemplateProblem> LoadRecipes(ILogger logger, string path, ContractContent content)
    {
        if (Read(logger, path) is not { } json)
        {
            logger.Error("Contracts generate no forces");
            return [];
        }

        var file = ForceRecipeFile.Parse(json, content);
        foreach (var error in file.FileErrors)
            logger.Error($"{RecipesFileName}: {error}");
        Recipes = file.Content;
        if (Recipes == null)
            logger.Error($"{RecipesFileName} has problems; contracts generate no forces");
        else
            logger.Info($"Loaded force recipes: {Recipes.Recipes.Count} recipe(s), {Recipes.Patterns.Count} squad pattern(s), {Recipes.Hostility.Count} hostility spawn(s)");
        return file.TemplateProblems;
    }

    // Returns the problems of templates with their forces.
    private static IReadOnlyList<TemplateProblem> LoadForces(ILogger logger, string path, ContractContent content)
    {
        if (Read(logger, path) is not { } json)
        {
            logger.Error("Contracts field no forces");
            return [];
        }

        var file = ForceFile.Parse(json, content, VariantIds());
        foreach (var error in file.FileErrors)
            logger.Error($"{ForcesFileName}: {error}");
        Forces = file.Content;
        if (Forces == null)
            logger.Error($"{ForcesFileName} has problems; contracts field no forces");
        else
            logger.Info($"Loaded force content: {Forces.Forces.Count} force(s), {Forces.Squads.Count} squad(s)");
        return file.TemplateProblems;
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
            logger.Info($"Loaded briefing content: {Briefings.Lines.Count} general line(s)");
    }

    private static void LoadTwists(ILogger logger, string path, ContractContent content)
    {
        if (Read(logger, path) is not { } json)
        {
            logger.Error("Contracts have no twists");
            return;
        }

        var file = TwistFile.Parse(json, content, Recipes);
        foreach (var error in file.Errors)
            logger.Error($"{TwistsFileName}: {error}");
        Twists = file.Content;
        if (Twists == null)
            logger.Error($"{TwistsFileName} has problems; contracts have no twists");
        else
            logger.Info($"Loaded twists: {Twists.Twists.Count}, on {Twists.Chance:0.##} of the contracts they fit");
    }

    private static void LoadEncounters(ILogger logger, string folder, World world, ContractContent content)
    {
        if (ContentFolder.Read(folder, "encounters", logger) is not { } files)
        {
            logger.Error("No encounters come up");
            return;
        }

        var file = EncounterFile.Parse(files, world, content);
        foreach (var error in file.Errors)
            logger.Error($"{EncounterFile.FolderName}/{error}");
        Encounters = file.Content;
        logger.Info($"Loaded encounters: {Encounters.Encounters.Count}, with {Encounters.Flags.Count} flag(s)");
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
