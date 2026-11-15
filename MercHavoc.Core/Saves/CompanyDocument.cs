using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Core.Saves;

/// <summary>
///     The outfit's company state, stored as <c>Company.json</c> in the slot's folder. Version 1 holds what the
///     outfit was founded with: the starting scenario, funds, roster and gear in stock.
/// </summary>
public sealed class CompanyDocument
{
    /// <summary>The document's file name in a slot.</summary>
    public const string FileName = "Company.json";

    /// <summary>The current <see cref="SchemaVersion" />.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Format version of the stored document.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Id of the starting scenario the outfit was founded with.</summary>
    public string ScenarioId { get; set; } = "";

    /// <summary>Funds in Scrip.</summary>
    public int Funds { get; set; }

    /// <summary>The outfit's units; the first is the one it fields first.</summary>
    public List<UnitSpec> Units { get; set; } = [];

    /// <summary>Items in stock beyond what the units carry.</summary>
    public List<GearStock> Gear { get; set; } = [];

    /// <summary>The company state of an outfit founded with <paramref name="scenario" />.</summary>
    public static CompanyDocument Found(StartingScenario scenario) => new()
    {
        ScenarioId = scenario.Id,
        Funds = scenario.StartingFunds,
        Units = scenario.Units.ToList(),
        Gear = scenario.Gear.ToList()
    };
}
