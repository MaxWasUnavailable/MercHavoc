using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The starting scenarios shipped as content (<see cref="FileName" /> next to the plugin, read once at startup),
///     and founding an outfit with one: the slot gets the outfit's company document with the starter units and their
///     loadouts. Item and variant references are checked against the loaded game items and the variants
///     (<see cref="UnitVariants" />) when an outfit is founded, and a unit that names a variant is built as it.
/// </summary>
[Feature(FeatureName)]
internal static class StartingScenarios
{
    /// <summary>The self-check feature of starting scenarios.</summary>
    public const string FeatureName = "Starting scenarios";

    /// <summary>The scenario content file's name.</summary>
    public const string FileName = "scenarios.json";

    private const string Unavailable = "Starting scenarios are unavailable; see the log.";

    private static ILogger _logger = null!;
    private static IReadOnlyList<StartingScenario> _scenarios = [];
    private static IReadOnlyList<StartingScenario>? _offered;

    /// <summary>The well-formed scenarios in file order; the first is the default. Empty while the feature is disabled.</summary>
    public static IReadOnlyList<StartingScenario> All => _scenarios;

    /// <summary>
    ///     The scenarios the New Game window offers: all of <see cref="All" /> but those with a fixed unit that needs a mod that
    ///     isn't installed, each logged once as info. Empty until the game's items are loaded; rebuilt when the installed mods change.
    /// </summary>
    public static IReadOnlyList<StartingScenario> Offered
    {
        get
        {
            ModRefresh.Poll();
            if (_offered != null)
                return _offered;
            var content = GameContent.Catalog();
            if (content.Count == 0)
                return [];

            var variants = UnitVariants.Current;
            var offered = new List<StartingScenario>();
            foreach (var scenario in _scenarios)
            {
                var check = scenario.Check(content, variants);
                if (check.Offered)
                    offered.Add(scenario);
                foreach (var reason in check.Unavailable)
                    _logger.Info($"{FileName}: {reason}; the scenario isn't offered");
            }

            return _offered = offered;
        }
    }

    /// <summary>A player-facing note if loading the scenarios failed in whole or in part; null if all loaded.</summary>
    public static string? LoadProblem { get; private set; }

    internal static void Initialize(ILogger logger, string path)
    {
        _logger = logger;
        ModRefresh.Refreshed += () => _offered = null;

        if (!Features.IsEnabled(typeof(StartingScenarios)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; new outfits can't be founded");
            LoadProblem = Unavailable;
            return;
        }

        ScenarioFile file;
        try
        {
            file = ScenarioFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the starting scenarios from {path}: {e.Message}");
            LoadProblem = Unavailable;
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        _scenarios = file.Scenarios;
        if (file.Errors.Count > 0)
            LoadProblem = _scenarios.Count == 0 ? Unavailable : "Some starting scenarios failed to load; see the log.";
        logger.Info($"Loaded {_scenarios.Count} starting scenario(s): {string.Join(", ", _scenarios.Select(s => s.Id))}");
    }

    /// <summary>The problems with <paramref name="scenario" />'s item and variant references among the loaded game items and the variants, and whether it is offered.</summary>
    public static ScenarioCheck Check(StartingScenario scenario) => scenario.Check(GameContent.Catalog(), UnitVariants.Current);

    /// <summary>
    ///     The scenario with id <paramref name="id" />, or the default for null, after checking its references against
    ///     the loaded game items and the variants, with its units built as the variants they name; throws
    ///     <see cref="InvalidOperationException" /> with a player-facing message if no scenario is available, there is no
    ///     such scenario, or it references items or variants that aren't there.
    /// </summary>
    public static StartingScenario Resolve(string? id)
    {
        if (_scenarios.Count == 0)
            throw new InvalidOperationException(Unavailable);

        var scenario = id == null ? Offered.FirstOrDefault() ?? _scenarios[0] : _scenarios.FirstOrDefault(s => s.Id == id)
                                                                              ?? throw new InvalidOperationException($"There is no starting scenario '{id}'.");

        var variants = UnitVariants.Current;
        var check = scenario.Check(GameContent.Catalog(), variants);
        if (!check.Offered)
            throw new InvalidOperationException($"The starting scenario '{scenario.Name}' needs a mod that isn't installed.");
        var problems = check.Errors;
        if (problems.Count > 0)
        {
            foreach (var problem in problems)
                _logger.Error($"{FileName}: {problem}");
            throw new InvalidOperationException($"The starting scenario '{scenario.Name}' doesn't match the game's items; see the log.");
        }

        return scenario.Resolve(variants);
    }

    /// <summary>The documents of an outfit founded with <paramref name="scenario" />, by file name.</summary>
    public static IReadOnlyDictionary<string, object> FoundingDocuments(StartingScenario scenario) =>
        new Dictionary<string, object> { [CompanyDocument.FileName] = CompanyDocument.From(Company.Found(scenario)) };

    /// <summary>Units and gear as readable text, with item names where the game has the items.</summary>
    public static string DescribeContents(IEnumerable<UnitSpec> units, IEnumerable<GearStock> gear)
    {
        var name = GameContent.Names();
        string Build(UnitSpec unit) => unit.Variant == null ? name(unit.Chassis) : UnitVariants.Current.Find(unit.Variant)?.Name ?? unit.Variant;
        return $"units [{string.Join(", ", units.Select(u => $"{u.Name} ({Build(u)}, condition {u.Condition:0.##})"))}], " +
               $"gear [{string.Join(", ", gear.Select(g => $"{g.Count}x {name(g.Item)}"))}]";
    }
}
