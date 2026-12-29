using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The starting scenarios shipped as content (<see cref="FileName" /> next to the plugin, read once at startup),
///     and founding an outfit with one: the slot gets the outfit's company document with the starter units and their
///     loadouts, the scenario's picks drawn from a seed. Item and variant references are checked against the loaded game
///     items and the variants (<see cref="UnitVariants" />) when an outfit is founded, and a unit that names a variant is
///     built as it.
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
    ///     The scenarios New Game offers: all of <see cref="All" /> but those with a fixed unit that needs a mod that
    ///     isn't installed or a pick left with too few options without it, each logged once as info, as is each pick option left
    ///     out. Empty until the game's items are loaded; rebuilt when the installed mods change.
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
                foreach (var reason in check.Skipped)
                    _logger.Info($"{FileName}: {reason}; the option is left out");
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
    ///     the loaded game items and the variants, with its units built as the variants they name and the pick options
    ///     missing for a mod left out; throws
    ///     <see cref="InvalidOperationException" /> with a player-facing message if no scenario is available, there is no
    ///     such scenario, it references items or variants that aren't there, or it has pilots and their content
    ///     couldn't be loaded.
    /// </summary>
    public static StartingScenario Resolve(string? id)
    {
        if (_scenarios.Count == 0)
            throw new InvalidOperationException(Unavailable);

        var scenario = id == null ? Offered.FirstOrDefault() ?? _scenarios[0] : _scenarios.FirstOrDefault(s => s.Id == id)
                                                                              ?? throw new InvalidOperationException($"There is no starting scenario '{id}'.");

        var variants = UnitVariants.Current;
        var content = GameContent.Catalog();
        var check = scenario.Check(content, variants);
        if (scenario.Pilots.Count > 0 && PilotContent.Book == null)
            throw new InvalidOperationException("The pilot files failed to load; see the log.");
        if (!check.Offered)
            throw new InvalidOperationException($"The starting scenario '{scenario.Name}' needs a mod that isn't installed.");
        var problems = check.Errors;
        if (problems.Count > 0)
        {
            foreach (var problem in problems)
                _logger.Error($"{FileName}: {problem}");
            throw new InvalidOperationException($"The starting scenario '{scenario.Name}' doesn't match the game's items; see the log.");
        }

        return scenario.Resolve(content, variants);
    }

    /// <summary>
    ///     The company of an outfit founded with <paramref name="scenario" />, its picks and pilots drawn with
    ///     <paramref name="seed" />, and its <paramref name="settings" />.
    /// </summary>
    public static Company Found(StartingScenario scenario, long seed, OutfitSettings settings) =>
        Company.Found(scenario, BaseContent.Catalog, seed, settings, PilotContent.Book);

    /// <summary>A scenario's unit, gear and damaged section entries as readable text, with item names where the game has the items.</summary>
    public static string DescribeContents(StartingScenario scenario)
    {
        var name = GameContent.Names();
        return $"units [{string.Join(", ", scenario.Units.Select(entry => Describe(entry, unit => Describe(unit, name))))}], " +
               $"gear [{string.Join(", ", scenario.Gear.Select(entry => Describe(entry, stock => Describe(stock, name))))}], " +
               $"damaged [{string.Join(", ", scenario.Damaged.Select(entry => Describe(entry, section => section)))}]";
    }

    /// <summary>What founding drew for a scenario's picks, one line per unit, item or damaged section.</summary>
    public static IReadOnlyList<string> DescribePicks(ScenarioRoll roll)
    {
        var name = GameContent.Names();
        return roll.PickedUnits.Select(unit => Describe(unit, name)).Concat(roll.PickedGear.Select(stock => Describe(stock, name)))
            .Concat(roll.PickedDamaged.Select(section => $"{section} damaged")).ToList();
    }

    /// <summary>
    ///     The start <paramref name="scenario" /> gives before its picks are drawn, each random unit named by the kinds of
    ///     chassis it can be; its units built as the variants they name, the options missing for a mod left out.
    /// </summary>
    /// <exception cref="ArgumentException">A unit names a variant that isn't there.</exception>
    public static ScenarioStart Preview(StartingScenario scenario)
    {
        var items = GameItems.Load();
        return ScenarioStart.Preview(scenario.Resolve(GameContent.Catalog(), UnitVariants.Current), unit => KindOf(items.Find(unit.Chassis)));
    }

    /// <summary>What <paramref name="unit" /> is built as: its variant's name, else its chassis's.</summary>
    public static string BuildName(UnitSpec unit) => Build(unit, GameContent.Names());

    // By the chassis's item type, as the vehicle builder names it.
    private static ChassisKind? KindOf(ItemData? chassis) => (chassis == null || chassis.ItemType == null ? null : chassis.ItemType.TypeName) switch
    {
        "Mech" => ChassisKind.Mech,
        "Wheeled" or "Tracked" => ChassisKind.Vehicle,
        "Hover" => ChassisKind.Hover,
        _ => null
    };

    private static string Describe<T>(ScenarioPick<T> entry, Func<T, string> describe) =>
        entry.IsFixed
            ? describe(entry.Options[0].Value)
            : $"pick {entry.Count} of [{string.Join(", ", entry.Options.Select(o => o.Weight == 1 ? describe(o.Value) : $"{describe(o.Value)} weight {o.Weight}"))}]" +
              (entry.Repeats ? " with repeats" : "");

    private static string Describe(UnitSpec unit, Func<string, string> name)
    {
        var build = Build(unit, name);
        var condition = unit.Condition < 1 ? $", condition {unit.Condition:0.##}" : "";
        return unit.Name == "" || unit.Name == build ? $"{build}{condition}" : $"{unit.Name} ({build}{condition})";
    }

    private static string Build(UnitSpec unit, Func<string, string> name) =>
        unit.Variant == null ? name(unit.Chassis) : UnitVariants.Current.Find(unit.Variant)?.Name ?? unit.Variant;

    private static string Describe(GearStock stock, Func<string, string> name) => $"{stock.Count}x {name(stock.Item)}";
}
