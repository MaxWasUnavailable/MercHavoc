using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Economy;

/// <summary>What a market listing is, which decides the offer slots it is drawn for.</summary>
public enum ListingKind
{
    /// <summary>A unit: a bare chassis or a variant.</summary>
    Unit,

    /// <summary>A weapon or an item variant of one.</summary>
    Weapon,

    /// <summary>A module or an item variant of one.</summary>
    Module,

    /// <summary>A plain chassis piece.</summary>
    Piece
}

/// <summary>How many of a listing an offer holds: from <paramref name="Min" /> to <paramref name="Max" />, both included.</summary>
public sealed record QuantityRange(int Min, int Max);

/// <summary>How the stock a faction sells to an outfit in its favour is drawn and priced.</summary>
/// <param name="Slots">The entries drawn for each faction with a stock.</param>
/// <param name="Discount">The share of the price taken off its entries.</param>
/// <param name="ExclusiveWeight">The draw weight of a build sold only there; other entries weigh 1.</param>
public sealed record FactionStockRules(int Slots, double Discount, double ExclusiveWeight);

/// <summary>
///     How the market's stock is drawn: per restock (the outfit's <see cref="Market.RestockDaysSetting" />)
///     <paramref name="Slots" /> offers of each kind drawn from that kind's pool. A listing's draw weight is the weight of
///     its grade at the contract ceiling (<paramref name="GradeWeights" />) times its rarity (1 for a stock item, a bare
///     chassis or a chassis's stock variant, <paramref name="VariantRarity" /> for another variant,
///     <paramref name="ItemVariantRarity" /> for an item variant, or its entry in <paramref name="Weights" />), and for a
///     piece of a chassis the outfit holds plain pieces of, <paramref name="HeldPieceFactor" />. The
///     <paramref name="Basics" /> are always sold, in any amount, and never drawn.
/// </summary>
/// <param name="Slots">The offers drawn per restock, by kind.</param>
/// <param name="GradeBands">
///     The highest price of grades 1 to 3, ascending, for units, weapons and modules; a higher price is grade 4. A piece
///     has its chassis's grade.
/// </param>
/// <param name="GradeWeights">The weight of grades 1 to 4 by contract ceiling.</param>
/// <param name="GearQuantities">The quantity of a weapon or module offer by grade, 1 to 4.</param>
/// <param name="UnitQuantity">The quantity of a unit offer.</param>
/// <param name="PieceQuantity">The quantity of a piece offer.</param>
/// <param name="VariantRarity">The rarity of a variant other than its chassis's stock variant.</param>
/// <param name="ItemVariantRarity">The rarity of an item variant.</param>
/// <param name="HeldPieceFactor">The factor on the weight of a piece of a chassis the outfit holds plain pieces of.</param>
/// <param name="Weights">Rarities that replace the computed one, by listing key.</param>
/// <param name="Basics">The listing keys always sold.</param>
/// <param name="FactionStock">The rules of faction stock.</param>
public sealed record StockRules(
    IReadOnlyDictionary<ListingKind, int> Slots,
    IReadOnlyDictionary<ListingKind, IReadOnlyList<int>> GradeBands,
    IReadOnlyDictionary<int, IReadOnlyList<int>> GradeWeights,
    IReadOnlyList<QuantityRange> GearQuantities,
    QuantityRange UnitQuantity,
    QuantityRange PieceQuantity,
    double VariantRarity,
    double ItemVariantRarity,
    double HeldPieceFactor,
    IReadOnlyDictionary<string, double> Weights,
    IReadOnlyList<string> Basics,
    FactionStockRules FactionStock)
{
    /// <summary>The number of grades.</summary>
    public const int Grades = 4;

    /// <summary>The lowest contract ceiling with a row of grade weights.</summary>
    public const int LowestCeiling = 2;

    /// <summary>The highest contract ceiling with a row of grade weights.</summary>
    public const int HighestCeiling = 8;

    /// <summary>Rules that draw no offers and keep no basics.</summary>
    public static StockRules None { get; } = new(
        new Dictionary<ListingKind, int>(),
        new Dictionary<ListingKind, IReadOnlyList<int>>(),
        new Dictionary<int, IReadOnlyList<int>> { [LowestCeiling] = [1, 0, 0, 0] },
        Enumerable.Repeat(new QuantityRange(1, 1), Grades).ToList(), new QuantityRange(1, 1), new QuantityRange(1, 1),
        1, 1, 1, new Dictionary<string, double>(), [], new FactionStockRules(0, 0, 1));

    /// <summary>The offers drawn per restock of <paramref name="kind" />.</summary>
    public int SlotsOf(ListingKind kind) => Slots.TryGetValue(kind, out var slots) ? slots : 0;

    /// <summary>These rules with the numbers of offers <paramref name="slots" /> has in place of theirs.</summary>
    public StockRules WithSlots(IReadOnlyDictionary<ListingKind, int> slots) =>
        this with { Slots = Slots.Keys.Union(slots.Keys).ToDictionary(kind => kind, kind => slots.TryGetValue(kind, out var own) ? own : SlotsOf(kind)) };

    /// <summary>These rules with <paramref name="added" /> offers more per restock, by kind.</summary>
    public StockRules WithMore(IReadOnlyDictionary<ListingKind, int> added) => this with
    {
        Slots = Slots.Keys.Union(added.Keys).ToDictionary(kind => kind, kind => SlotsOf(kind) + (added.TryGetValue(kind, out var more) ? more : 0))
    };

    /// <summary>The grade, 1 to 4, of a listing of <paramref name="kind" /> at <paramref name="price" />; a piece's price is its chassis's.</summary>
    public int Grade(ListingKind kind, int price) =>
        GradeBands.TryGetValue(kind == ListingKind.Piece ? ListingKind.Unit : kind, out var bands) ? 1 + bands.Count(band => price > band) : 1;

    /// <summary>The weights of grades 1 to 4 at the contract ceiling <paramref name="ceiling" />, or at the nearest ceiling with a row.</summary>
    public IReadOnlyList<int> GradeWeightsAt(int ceiling) => RowAt(GradeWeights, ceiling);

    /// <summary>The row of <paramref name="rows" /> at the contract ceiling <paramref name="ceiling" />, or at the nearest ceiling with one.</summary>
    internal static IReadOnlyList<int> RowAt(IReadOnlyDictionary<int, IReadOnlyList<int>> rows, int ceiling) =>
        rows.TryGetValue(ceiling, out var row)
            ? row
            : rows.OrderBy(entry => Math.Abs(entry.Key - ceiling)).ThenBy(entry => entry.Key).First().Value;

    /// <summary>The quantity of an offer of <paramref name="kind" /> and <paramref name="grade" />.</summary>
    public QuantityRange Quantity(ListingKind kind, int grade) => kind switch
    {
        ListingKind.Unit => UnitQuantity,
        ListingKind.Piece => PieceQuantity,
        _ => GearQuantities[Math.Max(1, Math.Min(Grades, grade)) - 1]
    };
}
