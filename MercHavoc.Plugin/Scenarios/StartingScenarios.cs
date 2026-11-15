using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DataManager;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Plugin.GameMode;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Scenarios;

/// <summary>
///     The starting scenarios shipped as content (<see cref="FileName" /> next to the plugin, read once at startup),
///     and founding an outfit with one: the slot gets the outfit's company document and the vehicle builder's loadout
///     document, so the outfit opens with its starter units fitted. Item references are checked against the loaded
///     game items when an outfit is founded.
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager._itemsData))]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager._playerLoadoutData))]
[RequiresMember(typeof(PlayerLoadoutManager), nameof(PlayerLoadoutManager.HandleVehicleSelection))]
internal static class StartingScenarios
{
    /// <summary>The self-check feature of starting scenarios.</summary>
    public const string FeatureName = "Starting scenarios";

    /// <summary>The scenario content file's name.</summary>
    public const string FileName = "scenarios.json";

    private const string Unavailable = "Starting scenarios are unavailable; see the log.";

    private static ILogger _logger = null!;
    private static IReadOnlyList<StartingScenario> _scenarios = [];

    /// <summary>The well-formed scenarios in file order; the first is the default. Empty while the feature is disabled.</summary>
    public static IReadOnlyList<StartingScenario> All => _scenarios;

    /// <summary>A player-facing note if loading the scenarios failed in whole or in part; null if all loaded.</summary>
    public static string? LoadProblem { get; private set; }

    internal static void Initialize(ILogger logger, string path)
    {
        _logger = logger;
        DebugState.Register("outfit-company", DescribeCompany);

        if (!Features.IsEnabled(typeof(StartingScenarios)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; new outfits can't be founded");
            LoadProblem = Unavailable;
            return;
        }

        DebugState.Register("loadout", DescribeLoadout);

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

    /// <summary>The problems with <paramref name="scenario" />'s item references among the loaded game items.</summary>
    public static IReadOnlyList<string> Problems(StartingScenario scenario) => scenario.Validate(GameContent.Catalog());

    /// <summary>
    ///     The scenario with id <paramref name="id" />, or the default for null, after checking its item references
    ///     against the loaded game items; throws <see cref="InvalidOperationException" /> with a player-facing message if
    ///     no scenario is available, there is no such scenario, or it references items the game doesn't have.
    /// </summary>
    public static (StartingScenario Scenario, ContentCatalog Content) Resolve(string? id)
    {
        if (_scenarios.Count == 0)
            throw new InvalidOperationException(Unavailable);

        var scenario = id == null ? _scenarios[0] : _scenarios.FirstOrDefault(s => s.Id == id)
                                                    ?? throw new InvalidOperationException($"There is no starting scenario '{id}'.");

        var content = GameContent.Catalog();
        var problems = scenario.Validate(content);
        if (problems.Count > 0)
        {
            foreach (var problem in problems)
                _logger.Error($"{FileName}: {problem}");
            throw new InvalidOperationException($"The starting scenario '{scenario.Name}' doesn't match the game's items; see the log.");
        }

        return (scenario, content);
    }

    /// <summary>Writes the company and loadout documents of an outfit founded with <paramref name="scenario" /> into its slot.</summary>
    public static void Found(SlotStore store, SlotId slot, StartingScenario scenario, ContentCatalog content)
    {
        store.WriteDocument(slot, CompanyDocument.FileName, CompanyDocument.Found(scenario));
        store.WriteDocument(slot, StartingLoadouts.FileName, StartingLoadouts.Document(scenario.Units, content));
    }

    /// <summary>
    ///     Selects the company's first unit in the vehicle builder. The game selects its default vehicle whenever the
    ///     loadout manager starts; for an outfit, its first unit takes that place.
    /// </summary>
    public static void SelectLeadUnit(PlayerLoadoutManager manager, CompanyDocument company)
    {
        var chassis = company.Units.FirstOrDefault()?.Chassis;
        if (chassis == null || manager._itemsData == null || manager._playerLoadoutData == null)
            return;

        var vehicle = manager._itemsData.Items.OfType<VehicleItemData>().FirstOrDefault(v => v != null && v.UnlockGuid == chassis);
        if (vehicle == null)
        {
            _logger.Warn($"The outfit's first unit has chassis '{chassis}', which the game doesn't have; keeping the default vehicle");
            return;
        }

        if (manager._playerLoadoutData.SelectedVehicleItem != vehicle)
            manager.HandleVehicleSelection(vehicle);
    }

    /// <summary>Units and gear as readable text, with item names where the game has the items.</summary>
    public static string DescribeContents(IEnumerable<UnitSpec> units, IEnumerable<GearStock> gear)
    {
        var name = GameContent.Names();
        return $"units [{string.Join(", ", units.Select(u => $"{u.Name} ({name(u.Chassis)}, condition {u.Condition:0.##})"))}], " +
               $"gear [{string.Join(", ", gear.Select(g => $"{g.Count}x {name(g.Item)}"))}]";
    }

    private static string DescribeCompany()
    {
        var company = SessionFlow.ActiveCompany;
        return company == null
            ? "none"
            : $"scenario {company.ScenarioId}, {company.Funds} Scrip, {DescribeContents(company.Units, company.Gear)}";
    }

    private static string DescribeLoadout()
    {
        var manager = Object.FindAnyObjectByType<PlayerLoadoutManager>();
        var loadout = manager == null ? null : manager._playerLoadoutData;
        if (loadout == null || loadout.SelectedVehicleItem == null)
            return "none";

        var weapons = loadout.SelectedWeaponItems
            .Select((item, mount) => (item, mount))
            .Where(w => w.item != null)
            .Select(w => $"{w.mount}:{w.item.ItemName}");
        var modules = loadout.SelectedModulesByGroup
            .Select((group, mount) => (group, mount))
            .SelectMany(g => (g.group.Slots ?? [])
                .Where((slot, index) => slot.Module != null && slot.AnchorIndex == index)
                .Select(slot => $"{g.mount}:{slot.Module.ItemName}"));
        return $"{loadout.SelectedVehicleItem.ItemName}; weapons [{string.Join(", ", weapons)}]; modules [{string.Join(", ", modules)}]";
    }
}
