using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Scenarios;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Commands;

/// <summary>The <c>merc market</c> subcommand: the market's prices and the active outfit's trades.</summary>
internal static class MarketReport
{
    public const string Usage =
        "market [list [chassis|variants|equipment|modules|pieces] | names | stock | restock | buy <item> [count] | buy variant <id> | buy piece <chassis> [count] | " +
        "buy faction <faction> <key> [count] | sell <item> [count] | sell unit <id> | sell piece <chassis>[/<variant>] [count]]";

    /// <summary>Lists the prices, or buys or sells and reports the trade.</summary>
    public static string Run(IReadOnlyList<string> args)
    {
        var action = args.Count > 1 ? args[1].ToLowerInvariant() : "list";
        switch (action)
        {
            case "list":
                return List(args.Count > 2 ? args[2].ToLowerInvariant() : null);
            case "names" when args.Count == 2:
                return TileNameCheck.Run(Market());
            case "stock" when args.Count == 2:
                return Stock(Market());
            case "restock" when args.Count == 2:
                OutfitMarket.RestockNext();
                return Stock(Market());
            case "buy" when args.Count == 4 && args[2].ToLowerInvariant() == "variant":
                return $"Bought unit {OutfitMarket.BuyVariant(args[3])}";
            case "buy" when args.Count is 5 or 6 && args[2].ToLowerInvariant() == "faction":
                return BuyFromFaction(args[3], args[4], Count(args, 5));
            case "buy" when args.Count is 4 or 5 && args[2].ToLowerInvariant() == "piece":
                return OutfitMarket.BuyPieces(args[3], Count(args, 4)).Description;
            case "sell" when args.Count is 4 or 5 && args[2].ToLowerInvariant() == "piece":
                return OutfitMarket.SellPieces(UnitAssembly.Parse(args[3]), Count(args, 4)).Description;
            case "buy" when args.Count is 3 or 4:
                var item = Market().Find(args[2]);
                var count = Count(args);
                if (item?.Kind != ContentKind.Vehicle)
                    return OutfitMarket.Buy(args[2], count).Description;
                return string.Join("\n", Enumerable.Range(0, count).Select(_ => $"Bought unit {OutfitMarket.BuyUnit(item.Item)}"));
            case "sell" when args.Count == 4 && args[2].ToLowerInvariant() == "unit":
                return int.TryParse(args[3], out var unitId) ? OutfitMarket.SellUnit(unitId).Description : throw UsageError();
            case "sell" when args.Count is 3 or 4:
                return OutfitMarket.Sell(args[2], Count(args)).Description;
            default:
                throw UsageError();
        }
    }

    private static string List(string? kind)
    {
        var market = Market();
        if (kind == "variants")
            return Variants(market);
        if (kind == "pieces")
            return Pieces(market);
        var filter = kind switch
        {
            null => (ContentKind?)null,
            "chassis" => ContentKind.Vehicle,
            "equipment" => ContentKind.Equipment,
            "modules" => ContentKind.Module,
            _ => throw UsageError()
        };
        var name = GameContent.Names();
        var lines = market.Items
            .Where(item => filter == null || item.Kind == filter)
            .Select(item => $"{item.Kind} | {item.Name} | buy {market.BuyPrice(item.Item)} | sell {market.SellPrice(item)} | {item.Item}" +
                            (item.Base == null ? "" : $" | variant of {name(item.Base)}") + InStock(market, item.Item))
            .ToList();
        if (ActiveOutfit.Company is { } company)
        {
            lines.Add("Units:");
            lines.AddRange(company.Units.Select(unit =>
                $"  {unit} | {name(unit.Chassis)} | condition {unit.Condition.ToString("0.##", CultureInfo.InvariantCulture)} | " +
                $"sell {market.SellPrice(unit)?.ToString() ?? "not traded"}"));
            lines.Add("Stock:");
            lines.AddRange(company.Stock.Items.Select(item =>
                $"  {item.Count}x {name(item.Item)} | sell {(market.Find(item.Item) is { } traded ? market.SellPrice(traded).ToString() : "not traded")} each"));
            lines.Add("Pieces:");
            lines.AddRange(company.ChassisPieces.Items.Select(pieces =>
                $"  {pieces.Count}x {UnitAssembly.Key(pieces.Piece)} | sell {market.PieceSellPrice(pieces.Piece.Chassis)?.ToString() ?? "not traded"} each"));
        }

        return string.Join("\n", lines);
    }

    private static string Variants(Market market)
    {
        var name = GameContent.Names();
        return market.Variants.Count == 0
            ? "No variants for sale"
            : string.Join("\n", market.Variants.Select(offer =>
                $"{offer.Variant.Name} | {name(offer.Variant.Chassis)} | buy {market.BuyPrice(ListingKeys.OfVariant(offer.Variant.Id))} | {offer.Variant.Id} | {UnitBayReport.Describe(offer.Variant.Loadout)}" +
                InStock(market, ListingKeys.OfVariant(offer.Variant.Id)) +
                (offer.Variant.Changes.Traits.Count == 0 ? "" : $" | {UnitBayReport.Describe(offer.Variant.Changes.Traits)}")));
    }

    // Buys count of the listing key from the stock of factionId: a variant or a chassis is bought one unit at a time.
    private static string BuyFromFaction(string factionId, string key, int count)
    {
        if (ListingKeys.Piece(key) is { } chassis)
            return OutfitMarket.BuyPieces(chassis, count, factionId).Description;
        if (ListingKeys.Variant(key) is { } variant)
            return string.Join("\n", Enumerable.Range(0, count).Select(_ => $"Bought unit {OutfitMarket.BuyVariant(variant, factionId)}"));
        if (Market().Find(key)?.Kind == ContentKind.Vehicle)
            return string.Join("\n", Enumerable.Range(0, count).Select(_ => $"Bought unit {OutfitMarket.BuyUnit(key, factionId)}"));
        return OutfitMarket.Buy(key, count, factionId).Description;
    }

    // The active outfit's stock where it stands: its restock, the sector and, per list, each entry with its price there and count left.
    private static string Stock(Market market)
    {
        var company = ActiveOutfit.Company ?? throw new CommandException("No outfit is being played.");
        var stock = company.Market;
        if (stock.NextRestock(company.Date) is not { } next)
            return "The stock has not been drawn";
        var name = GameContent.Names();
        var place = market.Place;
        var lines = new List<string>
        {
            $"Restock {stock.RestockNumber} on day {stock.RestockDay}; next restock day {next.Day}; sectors drawn: {string.Join(", ", stock.Sectors.Keys)}",
            $"In {(place.Sector == "" ? "no sector" : place.Sector)}, held by {place.Holder?.Label ?? "no one"}{(place.Contested ? ", contested" : "")}"
        };
        foreach (var list in stock.EntriesIn(place.Sector).GroupBy(entry => entry.List))
        {
            var general = list.Key == StockEntry.Offers;
            lines.Add($"{list.Key}{(general || place.IsHeldBy(list.Key) ? "" : " (not sold here)")}:");
            lines.AddRange(list.Select(entry =>
                $"  {entry.Kind} | {Describe(market, entry.Key, name)} | {market.BuyPrice(entry.Key, !general)?.ToString() ?? "not offered"} | " +
                $"{(entry.Count == 0 ? "sold out" : $"{entry.Count} left")} | {entry.Key}{(general && market.IsHoldersGear(entry.Key) ? " | holder's gear" : "")}"));
        }

        return string.Join("\n", lines);
    }

    private static string Describe(Market market, string key, System.Func<string, string> name) =>
        ListingKeys.Piece(key) is { } chassis ? $"{name(chassis)} piece"
        : ListingKeys.Variant(key) is { } variant ? market.FindVariant(variant)?.Variant.Name ?? variant
        : name(key);

    private static string Pieces(Market market)
    {
        var name = GameContent.Names();
        return string.Join("\n", market.Items.Where(item => item.Kind == ContentKind.Vehicle).Select(chassis =>
            $"{name(chassis.Item)} piece | buy {market.BuyPrice(ListingKeys.OfPiece(chassis.Item))} | sell {market.PieceSellPrice(chassis.Item)} | {chassis.Item}" +
            InStock(market, ListingKeys.OfPiece(chassis.Item))));
    }

    private static Market Market() => OutfitMarket.Stocked(out var unavailable) ?? throw new CommandException(unavailable);

    // " | basic" or " | 2 in stock" for what the active outfit's market sells, " | sold out" for an offer with none left.
    private static string InStock(Market market, string key) =>
        market.IsBasic(key) ? " | basic"
        : ActiveOutfit.Company is { } company && market.Offer(company, key) is { } offer ? offer.Count == 0 ? " | sold out" : $" | {offer.Count} in stock"
        : "";

    private static int Count(IReadOnlyList<string> args, int index = 3)
    {
        if (args.Count <= index)
            return 1;
        return int.TryParse(args[index], out var count) && count >= 1 ? count : throw new CommandException("The count must be a whole number of at least 1");
    }

    private static CommandException UsageError() => new($"Usage: merc {Usage}");
}
