using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Core.Scenarios;
using Newtonsoft.Json;

namespace MercHavoc.Core.Economy;

/// <summary>
///     A parsed market content file: JSON with a <c>schemaVersion</c>, the Scrip value of each research resource
///     (<c>resourceValues</c>), a price factor per kind of item (<c>kindFactors</c>: vehicle, equipment, module), the
///     rounding step (<c>roundTo</c>), the share of the price the market pays (<c>sellFraction</c>), fixed <c>prices</c>
///     per item, the share of its chassis's price a full set of chassis pieces costs (<c>pieceSetFactor</c>), what
///     differs by sector (<c>sectors</c>, <see cref="SectorMarketRules" />) and the
///     <c>stock</c> rules (<see cref="StockRules" />). Comments are allowed and unknown fields are errors, so a misspelt
///     field doesn't silently fall back to a default.
/// </summary>
public sealed class MarketFile
{
    /// <summary>The <c>schemaVersion</c> this parser reads.</summary>
    public const int CurrentSchemaVersion = 2;

    private static readonly JsonSerializerSettings Settings = new() { MissingMemberHandling = MissingMemberHandling.Error };

    private MarketFile(PricingRules? rules, StockRules? stock, IReadOnlyList<string> errors)
    {
        Rules = rules;
        Stock = stock;
        Errors = errors;
    }

    /// <summary>The pricing rules, or null if the file has problems.</summary>
    public PricingRules? Rules { get; }

    /// <summary>The stock rules, or null if the file has problems.</summary>
    public StockRules? Stock { get; }

    /// <summary>Problems found in the file.</summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>
    ///     Parses a market file. Problems are reported in <see cref="Errors" />, never thrown. Besides each value's range,
    ///     the file must close the loops between buying and selling: the faction's and the holder's discount each leave a price
    ///     at or above the most any market pays (at most 1 - <c>sellFraction</c> times <c>contestedWeapons</c>), and a full
    ///     set of pieces costs at least what the market pays for the unit they assemble, at the holder's discount too
    ///     (<c>pieceSetFactor</c> at least <c>sellFraction</c> / (1 - <c>holderDiscount</c>)).
    /// </summary>
    public static MarketFile Parse(string json)
    {
        FileDto? file;
        try
        {
            file = JsonConvert.DeserializeObject<FileDto>(json, Settings);
        }
        catch (JsonException e)
        {
            return Failed($"Invalid market file: {e.Message}");
        }

        if (file == null)
            return Failed("Invalid market file: it is empty");
        if (file.SchemaVersion != CurrentSchemaVersion)
            return Failed($"Unsupported market file schemaVersion {file.SchemaVersion}; expected {CurrentSchemaVersion}");

        var errors = new List<string>();
        var values = file.ResourceValues ?? new Dictionary<string, int>();
        errors.AddRange(values.Where(value => value.Value < 0).Select(value => $"resourceValues '{value.Key}' can't be negative"));

        var factors = new Dictionary<ContentKind, double>();
        foreach (var factor in file.KindFactors ?? new Dictionary<string, double>())
        {
            if (!Enum.TryParse<ContentKind>(factor.Key, true, out var kind) || !Enum.IsDefined(typeof(ContentKind), kind))
                errors.Add($"kindFactors '{factor.Key}' isn't a kind of item; expected vehicle, equipment or module");
            else if (factor.Value < 0)
                errors.Add($"kindFactors '{factor.Key}' can't be negative");
            else
                factors[kind] = factor.Value;
        }

        if (file.RoundTo < 1)
            errors.Add("roundTo must be at least 1");
        var sellFractionValid = file.SellFraction is >= 0 and <= 1;
        if (!sellFractionValid)
            errors.Add("sellFraction must be between 0 and 1");
        var sectors = file.Sectors ?? new SectorsDto();
        if (sectors.HolderWeight < 0)
            errors.Add("sectors.holderWeight can't be negative");
        if (sectors.ContestedWeapons < 1 || sectors.ContestedRepairs < 1)
            errors.Add("sectors.contestedWeapons and contestedRepairs must be at least 1");
        var mostPaid = sellFractionValid ? file.SellFraction * Math.Max(1, sectors.ContestedWeapons) : 0;
        CheckDiscount("sectors.holderDiscount", sectors.HolderDiscount, mostPaid, errors);
        if (sellFractionValid && sectors.HolderDiscount < 1 && file.PieceSetFactor * (1 - sectors.HolderDiscount) < file.SellFraction)
            errors.Add("pieceSetFactor, less sectors.holderDiscount, must be at least sellFraction " +
                       $"({file.SellFraction.ToString(CultureInfo.InvariantCulture)})");
        var prices = file.Prices ?? new Dictionary<string, int>();
        errors.AddRange(prices.Where(price => price.Value < 0).Select(price => $"prices '{price.Key}' can't be negative"));

        var stock = file.Stock == null ? null : ParseStock(file.Stock, mostPaid, errors);
        if (file.Stock == null)
            errors.Add("stock is missing");

        return errors.Count > 0
            ? new MarketFile(null, null, errors)
            : new MarketFile(new PricingRules(values, factors, file.RoundTo, file.SellFraction, prices, file.PieceSetFactor)
            {
                Sectors = new SectorMarketRules(sectors.HolderWeight, sectors.HolderDiscount, sectors.ContestedWeapons, sectors.ContestedRepairs)
            }, stock, []);
    }

    // A discount leaves at least mostPaid, the largest share of its price any market pays for something.
    private static void CheckDiscount(string path, double discount, double mostPaid, List<string> errors)
    {
        if (discount < 0 || discount > 1 - mostPaid)
            errors.Add($"{path} must be from 0 to 1 - sellFraction x sectors.contestedWeapons ({(1 - mostPaid).ToString("0.###", CultureInfo.InvariantCulture)})");
    }

    private static StockRules ParseStock(StockDto dto, double mostPaid, List<string> errors)
    {
        var slotsDto = dto.Slots ?? new SlotsDto();
        var slots = new Dictionary<ListingKind, int>
        {
            [ListingKind.Unit] = Slot("units", slotsDto.Units),
            [ListingKind.Weapon] = Slot("weapons", slotsDto.Weapons),
            [ListingKind.Module] = Slot("modules", slotsDto.Modules),
            [ListingKind.Piece] = Slot("pieces", slotsDto.Pieces)
        };

        var gradesDto = dto.Grades ?? new GradesDto();
        var bands = new Dictionary<ListingKind, IReadOnlyList<int>>
        {
            [ListingKind.Unit] = Bands("units", gradesDto.Units),
            [ListingKind.Weapon] = Bands("weapons", gradesDto.Weapons),
            [ListingKind.Module] = Bands("modules", gradesDto.Modules)
        };

        var weights = new Dictionary<int, IReadOnlyList<int>>();
        foreach (var row in dto.GradeWeights ?? new Dictionary<string, List<int>>())
        {
            if (!int.TryParse(row.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var ceiling))
                errors.Add($"stock.gradeWeights '{row.Key}' isn't a contract ceiling");
            else if (row.Value == null || row.Value.Count != StockRules.Grades || row.Value.Any(weight => weight < 0) || row.Value.Sum() == 0)
                errors.Add($"stock.gradeWeights '{row.Key}' must have {StockRules.Grades} weights of 0 or more, not all 0");
            else
                weights[ceiling] = row.Value;
        }

        var missing = Enumerable.Range(StockRules.LowestCeiling, StockRules.HighestCeiling - StockRules.LowestCeiling + 1)
            .Where(ceiling => dto.GradeWeights?.ContainsKey(ceiling.ToString(CultureInfo.InvariantCulture)) != true)
            .ToList();
        if (missing.Count > 0)
            errors.Add($"stock.gradeWeights needs a row for each ceiling from {StockRules.LowestCeiling} to {StockRules.HighestCeiling}; missing {string.Join(", ", missing)}");

        var quantities = dto.Quantities ?? new QuantitiesDto();
        var gear = quantities.Gear ?? [];
        if (gear.Count != StockRules.Grades)
            errors.Add($"stock.quantities.gear must have a range for each of the {StockRules.Grades} grades");
        var gearRanges = gear.Select(range => Quantity("gear", range)).ToList();

        var rarity = dto.Rarity ?? new RarityDto();
        if (rarity.Variant < 0 || rarity.ItemVariant < 0)
            errors.Add("stock.rarity values can't be negative");
        if (dto.HeldPieceFactor < 0)
            errors.Add("stock.heldPieceFactor can't be negative");
        var overrides = dto.Weights ?? new Dictionary<string, double>();
        errors.AddRange(overrides.Where(weight => weight.Value < 0).Select(weight => $"stock.weights '{weight.Key}' can't be negative"));

        var basics = dto.Basics ?? [];
        if (basics.Any(string.IsNullOrWhiteSpace))
            errors.Add("stock.basics has an empty entry");
        foreach (var repeated in basics.GroupBy(basic => basic, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1))
            errors.Add($"stock.basics lists '{repeated.Key}' more than once");

        var faction = dto.FactionStock ?? new FactionStockDto();
        if (faction.Slots < 0)
            errors.Add("stock.factionStock.slots can't be negative");
        CheckDiscount("stock.factionStock.discount", faction.Discount, mostPaid, errors);
        if (faction.ExclusiveWeight < 0)
            errors.Add("stock.factionStock.exclusiveWeight can't be negative");

        return new StockRules(slots, bands, weights, gearRanges, Quantity("units", quantities.Units), Quantity("pieces", quantities.Pieces),
            rarity.Variant, rarity.ItemVariant, dto.HeldPieceFactor,
            new Dictionary<string, double>(overrides, StringComparer.OrdinalIgnoreCase), basics,
            new FactionStockRules(faction.Slots, faction.Discount, faction.ExclusiveWeight));

        int Slot(string name, int value)
        {
            if (value < 0)
                errors.Add($"stock.slots.{name} can't be negative");
            return value;
        }

        IReadOnlyList<int> Bands(string name, List<int>? value)
        {
            var list = value ?? [];
            if (list.Count != StockRules.Grades - 1 || list[0] < 0 || list.Zip(list.Skip(1), (low, high) => high > low).Any(rises => !rises))
                errors.Add($"stock.grades.{name} must have {StockRules.Grades - 1} prices of 0 or more, each above the one before");
            return list;
        }

        QuantityRange Quantity(string name, List<int>? range)
        {
            if (range is not { Count: 2 } || range[0] < 1 || range[1] < range[0])
            {
                errors.Add($"stock.quantities.{name} must be ranges [min, max] with 1 <= min <= max");
                return new QuantityRange(1, 1);
            }

            return new QuantityRange(range[0], range[1]);
        }
    }

    private static MarketFile Failed(string error) => new(null, null, [error]);

    // The file's JSON shape. Field names match case-insensitively.
    private sealed class FileDto
    {
        public int SchemaVersion { get; set; }
        public Dictionary<string, int>? ResourceValues { get; set; }
        public Dictionary<string, double>? KindFactors { get; set; }
        public int RoundTo { get; set; }
        public double SellFraction { get; set; }
        public Dictionary<string, int>? Prices { get; set; }
        public StockDto? Stock { get; set; }
        public double PieceSetFactor { get; set; }
        public SectorsDto? Sectors { get; set; }
    }

    private sealed class SectorsDto
    {
        public double HolderWeight { get; set; } = SectorMarketRules.None.HolderWeight;
        public double HolderDiscount { get; set; } = SectorMarketRules.None.HolderDiscount;
        public double ContestedWeapons { get; set; } = SectorMarketRules.None.ContestedWeapons;
        public double ContestedRepairs { get; set; } = SectorMarketRules.None.ContestedRepairs;
    }

    private sealed class StockDto
    {
        public SlotsDto? Slots { get; set; }
        public GradesDto? Grades { get; set; }
        public Dictionary<string, List<int>>? GradeWeights { get; set; }
        public QuantitiesDto? Quantities { get; set; }
        public RarityDto? Rarity { get; set; }
        public double HeldPieceFactor { get; set; }
        public Dictionary<string, double>? Weights { get; set; }
        public List<string>? Basics { get; set; }
        public FactionStockDto? FactionStock { get; set; }
    }

    private sealed class SlotsDto
    {
        public int Units { get; set; }
        public int Weapons { get; set; }
        public int Modules { get; set; }
        public int Pieces { get; set; }
    }

    private sealed class GradesDto
    {
        public List<int>? Units { get; set; }
        public List<int>? Weapons { get; set; }
        public List<int>? Modules { get; set; }
    }

    private sealed class QuantitiesDto
    {
        public List<List<int>>? Gear { get; set; }
        public List<int>? Units { get; set; }
        public List<int>? Pieces { get; set; }
    }

    private sealed class RarityDto
    {
        public double Variant { get; set; }
        public double ItemVariant { get; set; }
    }

    private sealed class FactionStockDto
    {
        public int Slots { get; set; }
        public double Discount { get; set; }
        public double ExclusiveWeight { get; set; }
    }
}
