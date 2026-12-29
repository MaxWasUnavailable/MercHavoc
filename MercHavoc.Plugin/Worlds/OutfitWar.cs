using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Worlds;

/// <summary>
///     The war over the sectors around the outfit being played (<see cref="WarDocument.FileName" /> in its slot), drawn from
///     its founding seed. It is caught up on whenever the outfit's contracts are used (<see cref="CatchUp" />) and written
///     with its news when that changed it. Without a document, or with one that can't be used, it is fought again from the
///     founding day, with the settled contracts counted on their days, which gives the same news as well. A document that
///     can't be opened is left alone and tried again the next time; there is no war until then.
/// </summary>
/// <remarks>
///     Members throw <see cref="InvalidOperationException" /> with a player-facing message without an outfit. A war that
///     can't be had costs the outfit nothing else: boards are posted and contracts settled without it.
/// </remarks>
internal static class OutfitWar
{
    private static ILogger _logger = null!;
    private static SlotStore _store = null!;
    private static War? _war;
    private static News _news = News.None();
    private static Company? _warCompany;

    internal static void Initialize(ILogger logger, SlotStore store)
    {
        _logger = logger;
        _store = store;
        DebugState.Register("outfit-war", Describe);
    }

    /// <summary>The war as of today, or null when there is none, which the log tells of.</summary>
    public static War? Current
    {
        get
        {
            OutfitContracts.Book();
            return Loaded;
        }
    }

    /// <summary>The news up to today, newest first; the strategic map shows the first <see cref="News.Shown" />. Empty without a war.</summary>
    public static IReadOnlyList<NewsLine> NewsLines => Current == null ? [] : _news.Lines;

    /// <summary>What completing <paramref name="contract" /> today moves: the side it helps and by how many segments; null for nothing.</summary>
    public static (Holder Side, int Segments)? WinOf(Contract contract) =>
        Current is { } war && MoveOf(contract, true) is { Side: { } side } move ? (war.World.Holder(side)!, move.Segments) : null;

    private static War? Loaded => _war != null && _warCompany == ActiveOutfit.Company ? _war : null;

    /// <summary>
    ///     Counts the settled contracts of <paramref name="book" /> and what encounters did to fronts, where the war lacks
    ///     them, and lets the weeks up to the date of <paramref name="company" /> pass. Has to run before days pass for a settled contract, so it counts in the week it
    ///     ended in. A problem is logged and leaves the contracts alone.
    /// </summary>
    internal static void CatchUp(ContractBook book, Company company)
    {
        if (ContractRules.World is not { } world)
            return;

        try
        {
            var loaded = Loaded != null;
            if (!loaded)
                Load(world, company);
            var war = _war!;
            var before = (war.Week, war.LastContract, war.LastEncounter);
            var events = book.CountIn(war, OutfitWorld.Encounters?.Fronts).Concat(war.PassTo(company.Date)).ToList();
            Tell(events, id => book.History.Last(record => record.ContractId == id).Name);
            if (!loaded || before != (war.Week, war.LastContract, war.LastEncounter))
                Save();
        }
        catch (Exception e)
        {
            _logger.Error("Could not catch up on the war", e);
        }
    }

    /// <summary>What <paramref name="contract" /> does to its sector's front, by whether it is <paramref name="completed" />; null for nothing.</summary>
    internal static FrontMove? MoveOf(Contract contract, bool completed) =>
        Loaded is { } war && war.World.SectorOf(contract.Map, contract.Layout) is { } sector
            ? war.MoveOf(sector, contract.EmployerId, contract.TargetId, completed)
            : null;

    /// <summary>
    ///     Changes the war by <paramref name="change" />, which returns what happened, adds that to the news and saves both,
    ///     for testing; returns what happened.
    /// </summary>
    public static IReadOnlyList<WarEvent> Change(Func<War, IReadOnlyList<WarEvent>> change)
    {
        var events = change(Current ?? throw new InvalidOperationException("The war is unavailable; see the log."));
        Tell(events, _ => null);
        Save();
        return events;
    }

    /// <summary>A state for the log and debug commands.</summary>
    public static string Describe(SectorState state) =>
        $"{state.Holder.Label}{(state.Sector.Home ? ", home" : "")}" +
        (state.Contest is { } contest ? $", attacked by {contest.By.Label} ({contest.Front}/{SectorContest.Segments})" : "");

    /// <summary>An event for the log and debug commands.</summary>
    public static string Describe(WarEvent happened) => happened.Kind switch
    {
        WarEventKind.Opened => $"{happened.Attacker!.Label} attacks {happened.Sector.Name}, held by {happened.Holder.Label}",
        WarEventKind.Taken => $"{happened.Attacker!.Label} took {happened.Sector.Name} from {happened.Holder.Label}",
        WarEventKind.Held => $"{happened.Holder.Label} beat {happened.Attacker!.Label} off in {happened.Sector.Name}",
        WarEventKind.Quiet => "no front opened or ended",
        WarEventKind.Encounter => $"an encounter moved the front in {happened.Sector.Name}",
        _ => $"contract {happened.ContractId} completed in {happened.Sector.Name}"
    };

    // Throws when the document is there but can't be opened, so that it isn't replaced.
    private static void Load(World world, Company company)
    {
        var read = WarDocument.Read(_store.ReadDocument(ActiveOutfit.SlotId!, WarDocument.FileName), world, company.FoundingSeed);
        if (read.Problem != null)
            _logger.Warn($"{WarDocument.FileName} of outfit '{ActiveOutfit.Name}' can't be used: {read.Problem}; the war is fought again from the founding day");
        _war = read.War;
        _news = read.News;
        _warCompany = company;
        Tell(read.Untold, _ => null);
    }

    // Logs what happened and adds it to the news; nameOf gives a contract's name by its id.
    private static void Tell(IReadOnlyList<WarEvent> events, Func<string, string?> nameOf)
    {
        foreach (var happened in events)
        {
            _logger.Info($"War, {happened.Day}: {Describe(happened)}");
            if (ContractRules.News is { } content)
                _news.Add(happened, content, _war!.Seed, ActiveOutfit.Name!, happened.ContractId is { } id ? nameOf(id) : null);
        }
    }

    private static void Save() => _store.WriteDocument(ActiveOutfit.SlotId!, WarDocument.FileName, WarDocument.From(_war!, _news));

    private static string Describe()
    {
        if (ActiveOutfit.Company == null)
            return "none";

        try
        {
            return Current is { } war
                ? $"week {war.Week}, {string.Join("; ", war.Sectors.Where(s => s.Contest != null).Select(s => $"{s.Sector.Id} {Describe(s)}").DefaultIfEmpty("no front"))}"
                : "unavailable";
        }
        catch (InvalidOperationException e)
        {
            return e.Message;
        }
    }
}
