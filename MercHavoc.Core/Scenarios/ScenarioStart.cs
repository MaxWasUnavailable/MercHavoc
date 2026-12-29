using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Pilots;

namespace MercHavoc.Core.Scenarios;

/// <summary>How a starter unit's chassis moves, as the start of a scenario names a random unit.</summary>
public enum ChassisKind
{
    /// <summary>Legs.</summary>
    Mech,

    /// <summary>Wheels or tracks.</summary>
    Vehicle,

    /// <summary>Hover.</summary>
    Hover
}

/// <summary>
///     A starter unit as the New Game and Outfit Founded screens list it: a known unit, or a random one a pick will draw,
///     named by the kind of chassis it is (<see cref="Label" />), with the lowest and highest condition it can have.
/// </summary>
/// <param name="Unit">The unit; null for a random one.</param>
/// <param name="Label">The unit's name, or "Random Walker" and the like for a random one ("Random Unit" if it can be of several kinds).</param>
/// <param name="MinCondition">The lowest condition it can have.</param>
/// <param name="MaxCondition">The highest condition it can have.</param>
/// <param name="Drawn">True if a pick drew it.</param>
public sealed record StartUnit(UnitSpec? Unit, string Label, double MinCondition, double MaxCondition, bool Drawn = false)
{
    /// <summary>True for a unit a pick will draw.</summary>
    public bool IsRandom => Unit == null;
}

/// <summary>An item in stock as the New Game and Outfit Founded screens list it, or a pick's random items.</summary>
/// <param name="Item">The item's identifier; null for random items (<see cref="ScenarioStart.RandomItem" />).</param>
/// <param name="Count">How many: the stock's count, or the number of items a pick draws.</param>
/// <param name="Drawn">True if a pick drew it.</param>
public sealed record StartGear(string? Item, int Count, bool Drawn = false)
{
    /// <summary>True for the items a pick will draw.</summary>
    public bool IsRandom => Item == null;
}

/// <summary>A damaged section of the base as the New Game and Outfit Founded screens list it, or a pick's random sections.</summary>
/// <param name="Section">The section's id; null for random sections (<see cref="ScenarioStart.RandomSection" />).</param>
/// <param name="Count">The number of sections a pick draws, 1 for a known one.</param>
/// <param name="Drawn">True if a pick drew it.</param>
public sealed record StartDamage(string? Section, int Count, bool Drawn = false);

/// <summary>A founding pilot as the New Game and Outfit Founded screens list them.</summary>
/// <param name="Profile">Who they are; null until founding draws them.</param>
/// <param name="Skills">The levels of their skills.</param>
public sealed record StartPilot(PilotProfile? Profile, PilotSkills Skills);

/// <summary>
///     An outfit's start as a scenario gives it: before founding (<see cref="Preview" />), with a random row in place of
///     each unit a pick draws and one per pick of items or sections; after founding (<see cref="Drawn" />), what the picks drew.
/// </summary>
/// <param name="Units">The starter units, in the order the outfit gets them.</param>
/// <param name="Gear">The items in stock.</param>
/// <param name="Damaged">The damaged sections of the base.</param>
/// <param name="Pilots">The founding pilots.</param>
public sealed record ScenarioStart(
    IReadOnlyList<StartUnit> Units,
    IReadOnlyList<StartGear> Gear,
    IReadOnlyList<StartDamage> Damaged,
    IReadOnlyList<StartPilot> Pilots)
{
    /// <summary>The label of a pick's random items.</summary>
    public const string RandomItem = "Random Item";

    /// <summary>The label of a pick's random sections of the base.</summary>
    public const string RandomSection = "Random Section";

    private const string RandomUnitLabel = "Random Unit";

    /// <summary>
    ///     The start <paramref name="scenario" /> gives before its picks are drawn; <paramref name="kindOf" /> tells the kind
    ///     of a unit's chassis, null if it is none of them.
    /// </summary>
    public static ScenarioStart Preview(StartingScenario scenario, Func<UnitSpec, ChassisKind?> kindOf) =>
        new(scenario.Units.SelectMany(entry => entry.IsFixed ? [Known(entry.Options[0].Value, false)] : Random(entry, kindOf)).ToList(),
            scenario.Gear.Select(entry => entry.IsFixed ? new StartGear(entry.Options[0].Value.Item, entry.Options[0].Value.Count) : new StartGear(null, entry.Count))
                .ToList(),
            scenario.Damaged.Select(entry => entry.IsFixed ? new StartDamage(entry.Options[0].Value, 1) : new StartDamage(null, entry.Count)).ToList(),
            scenario.Pilots.Select(skills => new StartPilot(null, skills)).ToList());

    /// <summary>The start an outfit was founded with, drawn as <paramref name="roll" />, with its <paramref name="pilots" />.</summary>
    public static ScenarioStart Drawn(ScenarioRoll roll, IEnumerable<Pilot> pilots) =>
        new(roll.Units.Select(unit => Known(unit, roll.PickedUnits.Any(picked => ReferenceEquals(picked, unit)))).ToList(),
            roll.Gear.Select(stock => new StartGear(stock.Item, stock.Count, roll.PickedGear.Any(picked => ReferenceEquals(picked, stock)))).ToList(),
            roll.Damaged.Select(section => new StartDamage(section, 1, roll.PickedDamaged.Contains(section))).ToList(),
            pilots.Select(pilot => new StartPilot(pilot.Profile, pilot.Skills)).ToList());

    private static StartUnit Known(UnitSpec unit, bool drawn) => new(unit, unit.Name, unit.Condition, unit.Condition, drawn);

    private static IEnumerable<StartUnit> Random(ScenarioPick<UnitSpec> entry, Func<UnitSpec, ChassisKind?> kindOf)
    {
        var units = entry.Options.Select(option => option.Value).ToList();
        var row = new StartUnit(null, RandomLabel(units.Select(kindOf).ToList()), units.Min(unit => unit.Condition), units.Max(unit => unit.Condition));
        return Enumerable.Repeat(row, entry.Count);
    }

    // "Random Walker", "Random Vehicle" or "Random Hover Vehicle"; "Random Unit" if the kinds differ or one is unknown.
    private static string RandomLabel(IReadOnlyList<ChassisKind?> kinds) =>
        kinds.Distinct().ToList() is [{ } kind] ? $"Random {Name(kind)}" : RandomUnitLabel;

    private static string Name(ChassisKind kind) => kind switch
    {
        ChassisKind.Mech => "Walker",
        ChassisKind.Vehicle => "Vehicle",
        _ => "Hover Vehicle"
    };
}
