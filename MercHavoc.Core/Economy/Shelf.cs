using System;
using System.Collections.Generic;
using MercHavoc.Core.Factions;

namespace MercHavoc.Core.Economy;

/// <summary>Whether an entry of the market's shelves can be bought.</summary>
public enum ShelfState
{
    /// <summary>For sale.</summary>
    ForSale,

    /// <summary>An offer or faction entry with none left.</summary>
    SoldOut,

    /// <summary>A faction entry the outfit's standing shows but doesn't open.</summary>
    Locked
}

/// <summary>An entry of the market as an outfit sees it: a listing of one of its lists with its price, the count left and whether it can be bought.</summary>
/// <param name="List">The list it is in: <see cref="Basics" />, <see cref="StockEntry.Offers" /> or a faction's id.</param>
/// <param name="Key">The listing's key.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Price">What it sells for, a faction's discount taken off.</param>
/// <param name="FullPrice">Its price without a faction's discount.</param>
/// <param name="Count">The count left; null for a basic, which is sold in any amount.</param>
/// <param name="State">Whether it can be bought.</param>
public sealed record ShelfEntry(string List, string Key, ListingKind Kind, int Price, int FullPrice, int? Count, ShelfState State)
{
    /// <summary>The list of the basics.</summary>
    public const string Basics = "basics";

    /// <summary>The faction whose stock it is in, or null for a basic or a general offer.</summary>
    public string? FactionId => List is Basics or StockEntry.Offers ? null : List;

    /// <summary>The share of <see cref="FullPrice" /> taken off, in whole percent; 0 without a discount.</summary>
    public int DiscountPercent => FullPrice <= 0 ? 0 : (int)Math.Round(100.0 * (FullPrice - Price) / FullPrice, MidpointRounding.AwayFromZero);
}

/// <summary>The entries of a faction's stock an outfit's standing shows.</summary>
/// <param name="Faction">The faction.</param>
/// <param name="Entries">Its entries, in the order they were drawn.</param>
public sealed record FactionShelf(Faction Faction, IReadOnlyList<ShelfEntry> Entries);
