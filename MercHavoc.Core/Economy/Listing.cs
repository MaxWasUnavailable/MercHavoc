using System;

namespace MercHavoc.Core.Economy;

/// <summary>
///     Something the market can offer, as its stock is drawn from: an item or bare chassis (by its identifier), a variant
///     (<see cref="ListingKeys.OfVariant" />) or the plain pieces of a chassis (<see cref="ListingKeys.OfPiece" />).
/// </summary>
/// <param name="Key">The listing's key.</param>
/// <param name="Kind">What it is, which decides the offer slots it is drawn for.</param>
/// <param name="Grade">Its grade, 1 to 4, from its price (<see cref="StockRules.Grade" />).</param>
/// <param name="Rarity">The factor on its draw weight besides its grade's.</param>
/// <param name="Source">The chassis of a variant or of pieces, or the base item of an item variant; null for anything else.</param>
/// <param name="Type">The type of the item, or of its <paramref name="Source" /> (<see cref="PriceBasis.Type" />).</param>
public sealed record Listing(string Key, ListingKind Kind, int Grade, double Rarity, string? Source = null, string? Type = null);

/// <summary>The keys of market listings and stock entries. Keys match ignoring case.</summary>
public static class ListingKeys
{
    /// <summary>What the key of a variant starts with.</summary>
    public const string VariantPrefix = "variant:";

    /// <summary>What the key of a chassis's plain pieces starts with.</summary>
    public const string PiecePrefix = "piece:";

    /// <summary>The key of the variant <paramref name="id" />.</summary>
    public static string OfVariant(string id) => VariantPrefix + id;

    /// <summary>The key of the plain pieces of the chassis <paramref name="chassis" />.</summary>
    public static string OfPiece(string chassis) => PiecePrefix + chassis;

    /// <summary>The variant id of <paramref name="key" />, or null if it isn't a variant's.</summary>
    public static string? Variant(string key) => After(key, VariantPrefix);

    /// <summary>The chassis of <paramref name="key" />, or null if it isn't a piece's.</summary>
    public static string? Piece(string key) => After(key, PiecePrefix);

    private static string? After(string key, string prefix) =>
        key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? key.Substring(prefix.Length) : null;
}
