using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Worlds;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MercHavoc.Core.Encounters;

/// <summary>What the outfit does on a day an encounter can come up.</summary>
[JsonConverter(typeof(StringEnumConverter))]
public enum EncounterMoment
{
    /// <summary>It is on the road to a contract.</summary>
    Travel,

    /// <summary>It got to the place of a contract that day.</summary>
    Arrival,

    /// <summary>It waits, without a contract or at the place of one.</summary>
    Waiting
}

/// <summary>A short event that comes up while days pass: a text and two or three choices.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Title">Its title for the player.</param>
/// <param name="With">The id of the faction it is with, or null for nobody.</param>
/// <param name="At">When it can come up.</param>
/// <param name="Weight">Its weight in the draw, at least 1.</param>
/// <param name="When">What has to hold for it to come up.</param>
/// <param name="Text">Its lines, of which one is told: one of the most specific that apply.</param>
/// <param name="Choices">What the outfit can do.</param>
public sealed record Encounter(
    string Id,
    string Title,
    string? With,
    IReadOnlyList<EncounterMoment> At,
    int Weight,
    FactCondition When,
    IReadOnlyList<BriefingLine> Text,
    IReadOnlyList<EncounterChoice> Choices)
{
    /// <summary>The most days one of its outcomes costs.</summary>
    public int MostDays => Choices.SelectMany(choice => choice.Outcomes).Select(outcome => outcome.Effects.OfType<DaysEffect>().Sum(effect => effect.Days))
        .DefaultIfEmpty(0).Max();
}

/// <summary>Something the outfit can do in an encounter.</summary>
/// <param name="Text">What it does.</param>
/// <param name="When">What has to hold for it to be offered.</param>
/// <param name="Outcomes">What can come of it.</param>
public sealed record EncounterChoice(string Text, FactCondition When, IReadOnlyList<EncounterOutcome> Outcomes);

/// <summary>What can come of a choice.</summary>
/// <param name="Weight">Its weight in the draw, at least 1.</param>
/// <param name="Text">What happens, for the player.</param>
/// <param name="Effects">What it changes.</param>
public sealed record EncounterOutcome(int Weight, string Text, IReadOnlyList<EncounterEffect> Effects);

/// <summary>Something general the outfit is remembered for.</summary>
/// <param name="Id">Content id.</param>
/// <param name="Text">What it did, for authors and the log.</param>
/// <param name="Days">The days after which it is forgotten, or null for never.</param>
public sealed record EncounterFlag(string Id, string Text, int? Days);

/// <summary>How often encounters come up.</summary>
/// <param name="Travel">The chance in percent on a day of travel.</param>
/// <param name="Arrival">The chance on the day of an arrival.</param>
/// <param name="Waiting">The chance on a day waited.</param>
/// <param name="Rest">The days from one to the next, at least.</param>
/// <param name="Again">The days until the same one can come up again.</param>
public sealed record EncounterRules(int Travel, int Arrival, int Waiting, int Rest, int Again)
{
    /// <summary>No encounters.</summary>
    public static readonly EncounterRules None = new(0, 0, 0, 1, 1);

    /// <summary>The chance on a day of <paramref name="moment" />, from 0 to 1.</summary>
    public double ChanceAt(EncounterMoment moment) => moment switch
    {
        EncounterMoment.Travel => Travel,
        EncounterMoment.Arrival => Arrival,
        _ => Waiting
    } / 100.0;
}

/// <summary>What the player sees of an encounter before the choice. It holds nothing of what a choice brings.</summary>
/// <param name="Title">Its title.</param>
/// <param name="With">The id of the faction it is with, or null for nobody.</param>
/// <param name="Sector">The sector it came up in.</param>
/// <param name="Moment">What the outfit was doing.</param>
/// <param name="Text">Its text.</param>
/// <param name="Choices">The choices on offer.</param>
public sealed record EncounterView(string Title, string? With, Sector Sector, EncounterMoment Moment, string Text, IReadOnlyList<EncounterOption> Choices);

/// <summary>A choice on offer.</summary>
/// <param name="Index">Which of the encounter's choices it is, from 0; those that aren't on offer leave a gap.</param>
/// <param name="Text">What the outfit does.</param>
public sealed record EncounterOption(int Index, string Text);

/// <summary>The encounter content: the encounters, the flags they set and read, and how often they come up.</summary>
public sealed class EncounterContent(IReadOnlyList<Encounter> encounters, IReadOnlyList<EncounterFlag> flags, EncounterRules rules)
{
    /// <summary>The encounters.</summary>
    public IReadOnlyList<Encounter> Encounters { get; } = encounters;

    /// <summary>The flags.</summary>
    public IReadOnlyList<EncounterFlag> Flags { get; } = flags;

    /// <summary>How often they come up.</summary>
    public EncounterRules Rules { get; } = rules;

    /// <summary>The encounter with <paramref name="id" />, or null.</summary>
    public Encounter? Find(string id) => Encounters.FirstOrDefault(e => e.Id == id);

    /// <summary>The content without the encounters that bring an item <paramref name="exists" /> doesn't hold for.</summary>
    public EncounterContent Available(Func<string, bool> exists) => new(
        Encounters.Where(e => e.Choices.SelectMany(c => c.Outcomes).SelectMany(o => o.Effects).OfType<StockEffect>().All(s => exists(s.Item))).ToList(), Flags, Rules);

    /// <summary>
    ///     The encounter that comes up on <paramref name="today" />, or null for none. Chance and pick are drawn from
    ///     <paramref name="seed" /> and the day, so the same day gives the same one again. <paramref name="situation" /> is
    ///     asked for only when the chance hits. One that could bankrupt the outfit unseen at <paramref name="upkeep" /> rates
    ///     doesn't come up (<see cref="HidesBankruptcy" />).
    /// </summary>
    public WaitingEncounter? Roll(long seed, CalendarDate today, EncounterMoment moment, EncounterState state, Func<EncounterSituation> situation, UpkeepRates upkeep)
    {
        var random = SeededRandom.From(FormattableString.Invariant($"{seed}/encounter/{today.Day}"));
        if (!random.Chance(Rules.ChanceAt(moment)) || state.Met.Values.Any(day => today.Day - day < Rules.Rest))
            return null;

        var now = situation();
        var facts = now.Facts(Flags);
        var fitting = Encounters.Where(e => e.At.Contains(moment) && e.When.Matches(facts) &&
                                            !(state.Met.TryGetValue(e.Id, out var day) && today.Day - day < Rules.Again) &&
                                            !HidesBankruptcy(e, now.Company, upkeep)).ToList();
        return fitting.Count == 0 ? null : Begin(random.PickWeighted(fitting, e => e.Weight), now);
    }

    // True when an upkeep the funds don't cover falls due within the days the encounter could cost: no choice says that it
    // costs days, so the player couldn't see the end coming.
    private static bool HidesBankruptcy(Encounter encounter, Company company, UpkeepRates upkeep) =>
        encounter.MostDays is > 0 and var days && company.BankruptingUpkeep(days, upkeep) != null;

    /// <summary>
    ///     The encounter of <paramref name="state" /> that waits for a choice of the outfit of <paramref name="company" /> today,
    ///     or null: an outfit that has ended has none, and one the content doesn't have any more doesn't count.
    /// </summary>
    public WaitingEncounter? WaitingFor(Company company, EncounterState state) =>
        !company.HasEnded && state.WaitingOn(company.Date) is { } waiting && Find(waiting.Id) != null ? waiting : null;

    /// <summary><paramref name="encounter" /> as it comes up in <paramref name="situation" />, whatever its conditions.</summary>
    public WaitingEncounter Begin(Encounter encounter, EncounterSituation situation)
    {
        var facts = situation.Facts(Flags);
        var (values, plural) = situation.Placeholders();
        var fitting = encounter.Text.Where(line => line.When.Matches(facts))
            .Select(line => (line.When.Count, Text: BriefingText.Fill(line.Text, values, plural))).Where(line => line.Text != null).ToList();
        var texts = fitting.Where(line => line.Count == fitting.Max(l => l.Count)).Select(line => line.Text!).ToList();
        return new WaitingEncounter(encounter.Id, situation.Today, situation.Moment, situation.Random($"{encounter.Id}/text").Pick(texts));
    }

    /// <summary>What the player sees of <paramref name="waiting" />, or null when the content doesn't have it any more.</summary>
    public EncounterView? View(WaitingEncounter waiting, EncounterSituation situation)
    {
        if (Find(waiting.Id) is not { } encounter)
            return null;
        var facts = situation.Facts(Flags);
        var options = encounter.Choices.Select((choice, i) => (choice.When, Option: new EncounterOption(i, situation.Fill(choice.Text))))
            .Where(choice => choice.When.Matches(facts)).Select(choice => choice.Option).ToList();
        return new EncounterView(encounter.Title, encounter.With, situation.Sector, waiting.Moment, waiting.Text, options);
    }

    /// <summary>
    ///     What comes of the choice at <paramref name="index" /> of <paramref name="waiting" />. The outcome is drawn from the
    ///     founding seed, the day and the choice, and every change is worked out, but nothing is changed yet.
    /// </summary>
    /// <exception cref="ArgumentException">The encounter isn't known any more, or the choice isn't on offer.</exception>
    public AnsweredEncounter Answer(WaitingEncounter waiting, EncounterSituation situation, int index)
    {
        if (View(waiting, situation)?.Choices.All(option => option.Index != index) != false)
            throw new ArgumentException($"The choice {index} isn't on offer", nameof(index));

        var encounter = Find(waiting.Id)!;
        var random = situation.Random($"{encounter.Id}/{index}");
        var outcome = random.PickWeighted(encounter.Choices[index].Outcomes, o => o.Weight);
        var changes = outcome.Effects.Select(effect => effect.Resolve(situation, random)).OfType<EncounterChange>().ToList();
        return new AnsweredEncounter(FormattableString.Invariant($"{encounter.Id}@{waiting.Day.Day}"), encounter.Id, encounter.Title, waiting.Day,
            situation.Fill(outcome.Text), changes);
    }
}
