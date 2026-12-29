using System;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Encounters;
using MercHavoc.Core.Outfits;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.Worlds;

/// <summary>
///     The encounters of the outfit being played: one comes up as a day passes (<see cref="Roll" />) and waits until its
///     choice is made (<see cref="Answer" />). Until then no day passes and the accepted contract stays as it is
///     (<see cref="RequireAnswered" />). Its state is part of <see cref="OutfitWorld" />'s document.
/// </summary>
/// <remarks>
///     <para>
///         One that comes up is written before the company of its day is. If the game closes in between, the day hasn't
///         passed, what is stored counts for nothing, and the day rolls the same one again.
///     </para>
///     <para>
///         A choice is written first, with all it changes, and then applied by <see cref="OutfitContracts.Book" /> to the
///         contracts, the war and the company, each of which keeps the key of the last one it has. So whatever a closed game
///         left out is applied the next time the contracts are used, and nothing twice.
///     </para>
///     <para>Actions throw <see cref="InvalidOperationException" /> with a player-facing message when not possible.</para>
/// </remarks>
internal static class OutfitEncounters
{
    private static ILogger _logger = null!;

    /// <summary>
    ///     Raised after an encounter came up or its choice was made, once everything is saved. <see cref="Waiting" /> tells
    ///     which. An encounter that waited as the outfit was loaded raises nothing.
    /// </summary>
    public static event Action? Changed;

    /// <summary>
    ///     Whether encounters come up as days pass. Off, <see cref="Force" /> still brings one, and one that waits can still be
    ///     answered.
    /// </summary>
    public static bool RollsInPlay { get; set; }

    /// <summary>The encounters whose items the game has, or null without any content.</summary>
    public static EncounterContent? Content => ContractRules.Encounters?.Available(id => GameItems.Load().Find(id) != null);

    /// <summary>The encounter that waits for a choice, or null (<see cref="EncounterContent.WaitingFor" />).</summary>
    public static WaitingEncounter? Waiting =>
        ActiveOutfit.Company is { } company && OutfitWorld.Encounters is { Waiting: not null } state ? Content?.WaitingFor(company, state) : null;

    /// <summary>What the player sees of the one that waits, or null when none does.</summary>
    public static EncounterView? View => Waiting is { } waiting ? Content!.View(waiting, Situation()) : null;

    internal static void Initialize(ILogger logger)
    {
        _logger = logger;
        DebugState.Register("outfit-encounter", Describe);
    }

    /// <summary>What encounters look at today.</summary>
    /// <exception cref="InvalidOperationException">The outfit's contracts or its place can't be read.</exception>
    public static EncounterSituation Situation()
    {
        var book = OutfitContracts.Book();
        return new EncounterSituation(ActiveOutfit.Company!, book, OutfitWorld.Place, OutfitWorld.Encounters!, OutfitWorld.States, ContractRules.Content!, GameContent.Names());
    }

    /// <summary>
    ///     Makes the choice at <paramref name="index" /> (<see cref="EncounterOption.Index" />) of the encounter that waits and
    ///     applies what comes of it; returns that.
    /// </summary>
    public static AnsweredEncounter Answer(int index)
    {
        OutfitContracts.RequireInHub();
        ActiveOutfit.RequireBuilderClosed();
        var situation = Situation();
        var waiting = Waiting ?? throw new InvalidOperationException("No encounter waits for a choice.");
        var content = Content!;
        if (content.View(waiting, situation)!.Choices.All(option => option.Index != index))
            throw new InvalidOperationException("That choice isn't on offer.");

        var answered = content.Answer(waiting, situation, index);
        OutfitWorld.Save(situation.Place.With(answered), situation.Encounters.With(answered));
        _logger.Info($"Outfit '{ActiveOutfit.Name}', {answered.Day}: choice {index} in encounter '{answered.Id}': " +
                     string.Join(", ", answered.Changes.Select(Describe).DefaultIfEmpty("nothing changes")));
        var before = situation.Today;
        try
        {
            OutfitContracts.Book();
            if (situation.Today != before)
                ActiveOutfit.FollowDays();
        }
        finally
        {
            Changed?.Invoke();
        }

        return answered;
    }

    /// <summary>Brings the encounter <paramref name="id" /> up today, whatever its conditions and the chances, for testing. No day passes.</summary>
    public static void Force(string id)
    {
        OutfitContracts.RequireInHub();
        RequireAnswered();
        var content = Content ?? throw new InvalidOperationException("The encounters are unavailable; see the log.");
        var encounter = content.Find(id) ?? throw new InvalidOperationException($"There is no encounter '{id}'.");
        var situation = Situation();
        if (!IsApplied(situation.Encounters, situation.Company))
            throw new InvalidOperationException("The last encounter isn't applied yet; see the log.");
        if (situation.Encounters.Met.TryGetValue(id, out var day) && day == situation.Today.Day)
            throw new InvalidOperationException($"Encounter '{id}' was met today.");
        Keep(content.Begin(encounter, situation));
        if (Waiting == null)
            throw new InvalidOperationException("The encounter couldn't be written; see the log.");
        Tell();
    }

    /// <summary>Refuses while an encounter waits for a choice.</summary>
    internal static void RequireAnswered()
    {
        if (Waiting != null)
            throw new InvalidOperationException("An encounter waits for a choice.");
    }

    /// <summary>
    ///     The encounter that comes up on the day <paramref name="company" /> has got to, or null. Nothing is kept yet
    ///     (<see cref="Keep" />). A problem is logged and brings none.
    /// </summary>
    internal static WaitingEncounter? Roll(Company company, UpkeepRates upkeep)
    {
        if (!RollsInPlay || OutfitWorld.Encounters is not { } state || !IsApplied(state, company))
            return null;

        try
        {
            return Content?.Roll(company.FoundingSeed, company.Date, OutfitWorld.Place.MomentOn(company.Date), state, Situation, upkeep);
        }
        catch (Exception e)
        {
            _logger.Error("Could not roll an encounter", e);
            return null;
        }
    }

    /// <summary>
    ///     Writes that <paramref name="waiting" /> waits for a choice, or for null that none does; to be called before the
    ///     company of that day is saved. If it can't be written, the problem is logged and what waited before stays.
    /// </summary>
    internal static void Keep(WaitingEncounter? waiting)
    {
        if (OutfitWorld.Encounters is not { } state || state.Waiting == waiting)
            return;

        try
        {
            OutfitWorld.Save(OutfitWorld.Place, state with { Waiting = waiting });
            if (waiting != null)
                _logger.Info($"Outfit '{ActiveOutfit.Name}', {waiting.Day}: encounter '{waiting.Id}' ({waiting.Moment}) in {OutfitWorld.Sector.Name}");
        }
        catch (Exception e)
        {
            _logger.Error("Could not write the outfit's encounter", e);
        }
    }

    /// <summary>Raises <see cref="Changed" /> if one waits; to be called once the company of its day is saved.</summary>
    internal static void Tell()
    {
        if (Waiting != null)
            Changed?.Invoke();
    }

    /// <summary>
    ///     Applies the changes of the last encounter to <paramref name="company" />, with <paramref name="upkeep" /> for days
    ///     that pass, and saves it if it lacked them.
    /// </summary>
    internal static void ApplyTo(Company company, UpkeepRates upkeep)
    {
        if (OutfitWorld.Encounters?.Last is not { } last)
            return;

        var before = company.Date;
        if (!company.Apply(last, upkeep))
            return;
        _logger.Info($"Applied encounter '{last.Id}' of {last.Day} to the company" + (company.Date == before ? "" : $", days {before.Day} to {company.Date.Day}"));
        ActiveOutfit.Save();
    }

    // The changes of the last one are kept until the next is answered, so none comes up before the company has them.
    private static bool IsApplied(EncounterState state, Company company) => state.Last == null || state.Last.Key == company.LastEncounter;

    /// <summary>A change for the log and debug commands.</summary>
    public static string Describe(EncounterChange change) => change.Line ?? $"{change.Kind} {change.Id}";

    private static string Describe() =>
        ActiveOutfit.Company == null ? "none"
        : OutfitWorld.Encounters is not { } state ? "unavailable"
        : $"waiting {Waiting?.Id ?? "none"}, last {state.Last?.Key ?? "none"}, flags [{string.Join(", ", state.Flags.Select(flag => $"{flag.Key} day {flag.Value}"))}], " +
          $"rolls {(RollsInPlay ? "on" : "off")}";
}
