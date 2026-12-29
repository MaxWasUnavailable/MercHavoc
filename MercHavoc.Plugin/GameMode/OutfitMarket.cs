using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ManagerData;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Pilots;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Core.Worlds;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Items;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;
using MercHavoc.Plugin.Worlds;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     The market the outfit being played trades at. Prices follow the pricing rules in <see cref="FileName" /> (next
///     to the plugin, read once at startup) applied to the items in the game's item list and the research notes that
///     unlock them; it also trades the item variants (<see cref="ItemVariants" />) and sells the variants
///     (<see cref="UnitVariants" />) that appear on it, as far as the outfit's stock goes: the basics in the stock rules of
///     the same file, and the offers, drawn anew at the outfit's contract ceiling when the main game menu loads, when days
///     pass and when the market is used, once a restock has come or the outfit is in another sector (<see cref="Stocked" />).
///     What it sells and some prices go by the sector the outfit stands in and who holds it in the war. The research notes
///     are loaded from the main game menu on, so the market opens there.
/// </summary>
/// <remarks>
///     Every trade saves the company. Actions throw <see cref="InvalidOperationException" /> with a player-facing message
///     when not possible.
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(ItemsData), nameof(ItemsData.Items))]
[RequiresMember(typeof(ItemData), nameof(ItemData.ItemType))]
[RequiresMember(typeof(ItemTypeData), nameof(ItemTypeData.TypeName))]
[RequiresMember(typeof(ResearchNoteData), nameof(ResearchNoteData.Unlocks))]
[RequiresMember(typeof(ResearchNoteData), nameof(ResearchNoteData.ResourceCost))]
[RequiresMember(typeof(PlayerResource), nameof(PlayerResource.ResourceData))]
[RequiresMember(typeof(ResourceData), nameof(ResourceData.Name))]
internal static class OutfitMarket
{
    /// <summary>The self-check feature of the market.</summary>
    public const string FeatureName = "Market";

    /// <summary>The market content file's name.</summary>
    public const string FileName = "market.json";

    private static ILogger _logger = null!;
    private static PricingRules? _rules;
    private static StockRules? _stock;
    private static Market? _market;
    private static Market? _pricing;

    internal static void Initialize(ILogger logger, string path)
    {
        _logger = logger;
        ModRefresh.Refreshed += () =>
        {
            _market = null;
            _pricing = null;
        };
        DebugState.Register("market-restock", DescribeRestock);
        if (!Features.IsEnabled(typeof(OutfitMarket)))
        {
            logger.Warn($"Feature '{FeatureName}' is disabled; outfits can't trade");
            return;
        }

        MarketFile file;
        try
        {
            file = MarketFile.Parse(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Could not read the market prices from {path}: {e.Message}; outfits can't trade");
            return;
        }

        foreach (var error in file.Errors)
            logger.Error($"{FileName}: {error}");
        _rules = file.Rules;
        _stock = file.Stock;
        if (_rules == null)
        {
            logger.Error($"{FileName} has problems; outfits can't trade");
            return;
        }

        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == SessionFlow.HubScene)
                RestockQuietly();
        };
        ActiveOutfit.DaysPassed += RestockQuietly;
        ActiveOutfit.SettingChanged += RestockQuietly;
    }

    // Draws the active outfit's stock if a restock has come, or moves its next restock to a changed interval, from the
    // game's and the outfit's events; a failure is only logged.
    private static void RestockQuietly()
    {
        try
        {
            Stocked(out _);
        }
        catch (Exception e)
        {
            _logger.Warn($"Could not draw the market's stock: {e.Message}");
        }
    }

    /// <summary>
    ///     The market in no sector, for list prices, or null with the reason in <paramref name="unavailable" /> when it can't
    ///     open: the feature is disabled, the pricing rules didn't load, or the game's research notes aren't loaded yet.
    /// </summary>
    public static Market? Current(out string unavailable)
    {
        unavailable = "";
        ModRefresh.Poll();
        if (_market != null)
            return _market;

        if (_rules == null)
        {
            unavailable = Features.IsEnabled(typeof(OutfitMarket))
                ? "The market's prices are unavailable; see the log."
                : "The market is unavailable for this game version; see the log.";
            return null;
        }

        var notes = Resources.FindObjectsOfTypeAll<ResearchNoteData>();
        if (notes.Length == 0)
        {
            unavailable = "The market opens from the main game menu.";
            return null;
        }

        var book = UnitVariants.Current;
        var variants = book.In(VariantAvailability.Market).ToList();
        _market = new Market(Bases(notes, book.OptedIn(VariantAvailability.Market)), _rules, variants, ItemVariants.All, _stock,
            chassis => UnitAssembly.Needed(new ChassisPiece(chassis)) ?? 1, ContractRules.Reputation?.Factions);
        _logger.Info($"Opened the market with {_market.Items.Count} items and {_market.Variants.Count} variants for sale");
        foreach (var problem in _market.Problems)
            _logger.Warn(problem);
        return _market;
    }

    /// <summary>
    ///     The market, as <see cref="Current" />, where the active outfit stands, with its stock there and candidates for hire
    ///     drawn anew if they haven't been since the last restock; the outfit is saved when they are. A stock that can't be
    ///     drawn, as the outfit's contract ceiling is unavailable, is logged and kept as it is.
    /// </summary>
    public static Market? Stocked(out string unavailable)
    {
        var market = Current(out unavailable)?.At(Place());
        if (market == null || ActiveOutfit.Company is not { HasEnded: false } company)
            return market;

        try
        {
            var ceiling = OutfitContracts.Book().Reputation.Ceiling;
            var restocked = market.Restock(company, ceiling);
            var candidates = PilotContent.Book is { } pilots && HiringList.Restock(company, pilots, ceiling);
            if (restocked || candidates)
                Saved(company);
        }
        catch (InvalidOperationException e)
        {
            _logger.Warn($"Could not draw the market's stock: {e.Message}");
        }

        return market;
    }

    /// <summary>What repairs cost where the active outfit stands, as a factor.</summary>
    public static double RepairFactor => _rules?.Sectors.RepairsAt(Place()) ?? 1;

    // The sector the active outfit stands in, as the war has it today, or as on the founding day without a war; nowhere
    // without an outfit, the strategic map or contracts.
    private static MarketPlace Place()
    {
        if (ActiveOutfit.Company == null || ContractRules.World == null)
            return MarketPlace.Nowhere;
        try
        {
            var sector = OutfitWorld.Sector;
            return MarketPlace.In(OutfitWar.Current?.Of(sector) ?? new SectorState(sector, sector.Holder, sector.Contest));
        }
        catch (InvalidOperationException)
        {
            return MarketPlace.Nowhere;
        }
    }

    /// <summary>Draws the next restock of the active outfit's stock now, for testing, and saves the outfit.</summary>
    public static void RestockNext()
    {
        var market = Required();
        var company = Running();
        var ceiling = OutfitContracts.Book().Reputation.Ceiling;
        market.RestockNext(company, ceiling);
        if (PilotContent.Book is { } pilots)
            HiringList.Restock(company, pilots, ceiling);
        Saved(company);
    }

    private static void Saved(Company company)
    {
        _logger.Info($"Outfit '{ActiveOutfit.Name}': market stock of restock {company.Market.RestockNumber} (day {company.Market.RestockDay}, every " +
                     $"{company.Market.RestockDays} days), {string.Join(", ", company.Market.Sectors.Select(sector => $"{sector.Value.Count} entries in {sector.Key}"))}, " +
                     $"{company.Pilots.Hiring.Candidates.Count} pilots for hire");
        ActiveOutfit.Save();
    }

    // The active outfit's market stock for dump-state: the restock it was drawn at and the next one.
    private static string DescribeRestock() =>
        ActiveOutfit.Company is not { } company ? "none"
        : company.Market.NextRestock(company.Date) is { } next ? $"restock {company.Market.RestockNumber} (day {company.Market.RestockDay}), next day {next.Day}"
        : "undrawn";

    /// <summary>
    ///     A market of every installed item, modded chassis included, without variants and item variants: the prices that
    ///     derived content is worked out from. Null when the market can't open.
    /// </summary>
    public static Market? Pricing()
    {
        ModRefresh.Poll();
        if (_pricing != null)
            return _pricing;
        if (_rules == null || Resources.FindObjectsOfTypeAll<ResearchNoteData>() is not { Length: > 0 } notes)
            return null;
        var moddedChassis = GameItems.Load().All.Where(item => !GameContent.IsVanilla(item)).Select(item => item.UnlockGuid).ToList();
        return _pricing = new Market(Bases(notes, moddedChassis), _rules);
    }

    /// <summary>The market price of <paramref name="item" />, which prices restoring a locked item; 0 if it isn't traded or the market is unavailable.</summary>
    public static int ItemPrice(string item) => Current(out _)?.Find(item)?.Price ?? 0;

    /// <summary>Buys <paramref name="count" /> of the item <paramref name="item" /> into the outfit's stock, from the stock of <paramref name="factionId" /> if given.</summary>
    public static LedgerEntry Buy(string item, int count, string? factionId = null) => Trade(market => market.Buy(Running(), item, count, Access(factionId)));

    /// <summary>Sells <paramref name="count" /> of the item <paramref name="item" /> from the outfit's stock.</summary>
    public static LedgerEntry Sell(string item, int count) => Trade(market => market.Sell(Running(), item, count));

    /// <summary>Buys <paramref name="count" /> plain chassis pieces of <paramref name="chassis" /> into the outfit's stock, from the stock of <paramref name="factionId" /> if given.</summary>
    public static LedgerEntry BuyPieces(string chassis, int count, string? factionId = null) =>
        Trade(market => market.BuyPieces(Running(), chassis, count, Access(factionId)));

    /// <summary>Sells <paramref name="count" /> chassis pieces of <paramref name="piece" /> from the outfit's stock.</summary>
    public static LedgerEntry SellPieces(ChassisPiece piece, int count) => Trade(market => market.SellPieces(Running(), piece, count));

    /// <summary>Buys a bare unit of chassis <paramref name="chassis" />, from the stock of <paramref name="factionId" /> if given, swapped in if no unit is active.</summary>
    public static UnitInstance BuyUnit(string chassis, string? factionId = null) => BuyUnit((market, company) => market.BuyUnit(company, chassis, Access(factionId)));

    private static UnitInstance BuyUnit(Func<Market, Company, UnitInstance> buy)
    {
        var market = Required();
        var company = Running();
        var unit = buy(market, company);
        _logger.Info($"Outfit '{ActiveOutfit.Name}': bought unit {unit}");
        ActiveOutfit.Save();
        UnitBay.FollowRoster();
        return unit;
    }

    /// <summary>
    ///     Buys a unit of the variant <paramref name="id" /> with its loadout fitted, from the stock of
    ///     <paramref name="factionId" /> if given, swapped in if no unit is active.
    /// </summary>
    public static UnitInstance BuyVariant(string id, string? factionId = null) => BuyUnit((market, company) => market.BuyVariant(company, id, Access(factionId)));

    /// <summary>Sells the unit <paramref name="unitId" />; its fitted items go back to stock. Another unit is swapped in if it was the active one.</summary>
    public static LedgerEntry SellUnit(int unitId)
    {
        var entry = Trade(market => market.SellUnit(Running(), unitId));
        UnitBay.FollowRoster();
        return entry;
    }

    private static LedgerEntry Trade(Func<Market, LedgerEntry> trade)
    {
        var entry = trade(Required());
        _logger.Info($"Outfit '{ActiveOutfit.Name}': {entry.Description} ({entry.Amount} Scrip)");
        ActiveOutfit.Save();
        return entry;
    }

    // A purchase from the stock of factionId, gated by the outfit's reputation; null for the general stock.
    private static FactionAccess? Access(string? factionId) => factionId == null ? null : new FactionAccess(factionId, OutfitContracts.Book().Reputation);

    private static Market Required() => Stocked(out var unavailable) ?? throw new InvalidOperationException(unavailable);

    private static Company Running()
    {
        var company = ActiveOutfit.Company ?? throw new InvalidOperationException("No outfit is being played.");
        if (company.End != null)
            throw new InvalidOperationException($"The outfit has ended. {Slot.Describe(company.End)}.");
        return company;
    }

    // The items in the game's item list, but its support items and the modded items no market variant requires (<paramref name="optedIn" />),
    // with the resource cost of each research note that unlocks them.
    private static IEnumerable<PriceBasis> Bases(IEnumerable<ResearchNoteData> notes, IReadOnlyCollection<string> optedIn)
    {
        var isSupport = GameContent.IsSupport();
        var costs = notes
            .Where(note => note != null && note.Unlocks != null)
            .SelectMany(note => note.Unlocks.Where(item => item != null).Select(item => (item.UnlockGuid, Cost: Cost(note))))
            .ToLookup(pair => pair.UnlockGuid, pair => pair.Cost, StringComparer.OrdinalIgnoreCase);
        return Resources.FindObjectsOfTypeAll<ItemsData>()
            .Where(list => list != null && list.Items != null)
            .SelectMany(list => list.Items)
            .Where(item => item != null && !string.IsNullOrEmpty(item.UnlockGuid) && !isSupport(item) &&
                           !ModRequirement.IsExcluded(!GameContent.IsVanilla(item), item.UnlockGuid, optedIn))
            .Select(item => GameContent.KindOf(item) is { } kind
                ? new PriceBasis(item.UnlockGuid, GameItems.DisplayName(item), kind, costs[item.UnlockGuid].ToList(),
                    item.ItemType != null ? item.ItemType.TypeName : null)
                : null)
            .Where(basis => basis != null)
            .Select(basis => basis!);
    }

    private static IReadOnlyList<ResourceAmount> Cost(ResearchNoteData note) =>
        (note.ResourceCost ?? [])
        .Where(cost => cost != null && cost.ResourceData != null)
        .Select(cost => new ResourceAmount(cost.ResourceData.Name, cost.Amount))
        .ToList();
}
