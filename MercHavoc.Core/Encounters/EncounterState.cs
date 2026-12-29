using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Worlds;

namespace MercHavoc.Core.Encounters;

/// <summary>An encounter that waits for a choice.</summary>
/// <param name="Id">The encounter's id.</param>
/// <param name="Day">The day it came up.</param>
/// <param name="Moment">What the outfit was doing.</param>
/// <param name="Text">Its text, filled in.</param>
public sealed record WaitingEncounter(string Id, CalendarDate Day, EncounterMoment Moment, string Text);

/// <summary>An encounter whose choice was made.</summary>
/// <param name="Key">What tells it apart from every other: the id and the day. Each document that has its changes keeps it.</param>
/// <param name="Id">The encounter's id.</param>
/// <param name="Title">Its title.</param>
/// <param name="Day">The day it came up.</param>
/// <param name="Text">What happened, for the player.</param>
/// <param name="Changes">What changed.</param>
public sealed record AnsweredEncounter(string Key, string Id, string Title, CalendarDate Day, string Text, IReadOnlyList<EncounterChange> Changes);

/// <summary>What an encounter did to a front.</summary>
/// <param name="Key">The encounter's key (<see cref="AnsweredEncounter.Key" />).</param>
/// <param name="Day">The day it came up.</param>
/// <param name="Move">How the front moved.</param>
public sealed record EncounterFront(string Key, CalendarDate Day, FrontMove Move);

/// <summary>What an outfit keeps of its encounters.</summary>
public sealed record EncounterState
{
    /// <summary>Nothing yet.</summary>
    public static readonly EncounterState None = new();

    /// <summary>The flags that were set and the day of each; some can have lapsed (<see cref="FlagsOn" />).</summary>
    public IReadOnlyDictionary<string, int> Flags { get; init; } = new Dictionary<string, int>();

    /// <summary>The day each encounter was last met, by its id.</summary>
    public IReadOnlyDictionary<string, int> Met { get; init; } = new Dictionary<string, int>();

    /// <summary>The one that came up last, until its choice is made.</summary>
    public WaitingEncounter? Waiting { get; init; }

    /// <summary>The last one answered, whose changes the other documents may still lack.</summary>
    public AnsweredEncounter? Last { get; init; }

    /// <summary>What encounters did to fronts, oldest first.</summary>
    public IReadOnlyList<EncounterFront> Fronts { get; init; } = [];

    /// <summary>
    ///     The one that waits for a choice on <paramref name="today" />. No day passes while one waits, so one of another day
    ///     belongs to a day that didn't come to pass.
    /// </summary>
    public WaitingEncounter? WaitingOn(CalendarDate today) => Waiting?.Day == today ? Waiting : null;

    /// <summary>The flags of <paramref name="declared" /> that are set on <paramref name="today" />.</summary>
    public IReadOnlyCollection<string> FlagsOn(CalendarDate today, IReadOnlyList<EncounterFlag> declared) => declared
        .Where(flag => Flags.TryGetValue(flag.Id, out var set) && (flag.Days == null || today.Day - set < flag.Days)).Select(flag => flag.Id).ToList();

    /// <summary>The state once <paramref name="answered" /> is: it doesn't wait any more, and its flags and fronts are kept.</summary>
    public EncounterState With(AnsweredEncounter answered)
    {
        var day = answered.Day.Day;
        var flags = Flags.ToDictionary(flag => flag.Key, flag => flag.Value);
        foreach (var change in answered.Changes)
        {
            if (change.Kind == EncounterChangeKind.SetFlag)
                flags[change.Id!] = day;
            else if (change.Kind == EncounterChangeKind.ClearFlag)
                flags.Remove(change.Id!);
        }

        return new EncounterState
        {
            Flags = flags,
            Met = Met.Where(met => met.Key != answered.Id).Append(new KeyValuePair<string, int>(answered.Id, day)).ToDictionary(met => met.Key, met => met.Value),
            Last = answered,
            Fronts = Fronts.Concat(answered.Changes.Where(change => change.Kind == EncounterChangeKind.Front)
                .Select(change => new EncounterFront(answered.Key, answered.Day, new FrontMove(change.Id!, change.Side, change.Amount)))).ToList()
        };
    }
}

/// <summary>Everything an encounter looks at.</summary>
/// <param name="Company">The outfit's company, on the day it comes up.</param>
/// <param name="Book">Its contracts and reputation.</param>
/// <param name="Place">Where it is.</param>
/// <param name="Encounters">What it met before.</param>
/// <param name="States">Who has each sector, by sector id.</param>
/// <param name="Contracts">The contract content.</param>
/// <param name="NameOf">The name of an item or chassis, by its key.</param>
public sealed record EncounterSituation(
    Company Company,
    ContractBook Book,
    Whereabouts Place,
    EncounterState Encounters,
    IReadOnlyDictionary<string, SectorState> States,
    ContractContent Contracts,
    Func<string, string> NameOf)
{
    /// <summary>The placeholder of the sector's name.</summary>
    public const string SectorPlaceholder = "sector";

    /// <summary>The outfit's calendar.</summary>
    public CalendarDate Today => Company.Date;

    /// <summary>The sector the outfit is in.</summary>
    public Sector Sector => Place.SectorOn(Today);

    /// <summary>Who has that sector.</summary>
    public SectorState State => States[Sector.Id];

    /// <summary>What the outfit is doing.</summary>
    public EncounterMoment Moment => Place.MomentOn(Today);

    /// <summary>True while there are days left of a trip.</summary>
    public bool OnTheRoad => Moment == EncounterMoment.Travel;

    /// <summary>The units that can deploy.</summary>
    public IEnumerable<UnitInstance> FitUnits => Company.Units.Where(unit => Company.StateOf(unit).Readiness == UnitReadiness.Ready);

    /// <summary>The random sequence of <paramref name="part" /> of today's encounter.</summary>
    public SeededRandom Random(string part) => SeededRandom.From(FormattableString.Invariant($"{Company.FoundingSeed}/encounter/{Today.Day}/{part}"));

    /// <summary>What conditions are matched against, with the flags of <paramref name="flags" /> that are set.</summary>
    public Facts Facts(IReadOnlyList<EncounterFlag> flags)
    {
        var values = new Dictionary<string, IReadOnlyList<string>>
        {
            ["sector"] = [Sector.Id],
            ["biome"] = [Sector.Biome],
            ["holder"] = [State.Holder.Id],
            ["contested"] = [YesNo(State.Contest != null)],
            ["home"] = [YesNo(Sector.Home)],
            ["water"] = [YesNo(Place.IsOnWater(Today))],
            ["damaged"] = [YesNo(FitUnits.Any(unit => unit.Condition < 1))]
        };
        var numbers = new Dictionary<string, int> { ["day"] = Today.Day, ["scrip"] = Company.Funds, ["ceiling"] = Book.Reputation.Ceiling };
        foreach (var faction in Contracts.Factions)
            numbers[KnownFacts.Standing(faction.Id)] = Book.Reputation.StandingWith(faction.Id);
        if (Book.Accepted is { } contract)
        {
            values["employer"] = [contract.EmployerId];
            values["target"] = [contract.TargetId];
            values["type"] = [contract.Type ?? ""];
            numbers[BriefingCondition.DifficultyKey] = contract.Difficulty;
        }

        return new Facts(values, numbers, Encounters.FlagsOn(Today, flags));
    }

    /// <summary><paramref name="text" />, which has no placeholder but the sector's, filled in.</summary>
    public string Fill(string text) => BriefingText.Fill(text, new Dictionary<string, string?> { [SectorPlaceholder] = Sector.Name })!;

    /// <summary>The values of the placeholders, those of the accepted contract among them, and the ones that are plural.</summary>
    internal (IReadOnlyDictionary<string, string?> Values, IReadOnlyCollection<string> Plural) Placeholders()
    {
        var values = Book.Accepted == null ? new Dictionary<string, string?>() : BriefingText.Values(Book.Accepted, Contracts).ToDictionary(v => v.Key, v => v.Value);
        values[SectorPlaceholder] = Sector.Name;
        return (values, Book.Accepted == null ? [] : BriefingText.Plural(Book.Accepted, Contracts));
    }

    /// <summary>What the conditions of encounters can ask for, with the flags <paramref name="flags" /> declared.</summary>
    internal static KnownFacts Known(World world, ContractContent contracts, IReadOnlyCollection<string> flags)
    {
        var ofContracts = BriefingCondition.Known(contracts);
        HashSet<string> yesNo = [YesNo(true), YesNo(false)];
        return new KnownFacts(new Dictionary<string, HashSet<string>?>
        {
            ["sector"] = world.Sectors.Select(s => s.Id).ToHashSet(),
            ["biome"] = world.Sectors.Select(s => s.Biome).ToHashSet(),
            ["holder"] = world.Holders.Select(h => h.Id).ToHashSet(),
            ["contested"] = yesNo, ["home"] = yesNo, ["water"] = yesNo, ["damaged"] = yesNo,
            ["employer"] = ofContracts["employer"], ["target"] = ofContracts["target"], ["type"] = ofContracts["type"]
        })
        {
            Ranges = new Dictionary<string, IntRange>
            {
                ["day"] = new(1, int.MaxValue), ["scrip"] = new(0, int.MaxValue), ["ceiling"] = new(1, 10), [BriefingCondition.DifficultyKey] = new(1, 10)
            },
            Factions = contracts.Factions.Select(f => f.Id).ToList(),
            Flags = flags,
            Unknown = "there is no"
        };
    }

    private static string YesNo(bool value) => value ? "yes" : "no";
}
