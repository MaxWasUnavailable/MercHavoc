using MercHavoc.Core.Economy;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Plugin.Debriefs;
using MercHavoc.Plugin.Scenarios;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>What the market shows a listing by.</summary>
/// <param name="item">The item or chassis whose picture and type its tile has.</param>
/// <param name="full">Its whole name, on its card and in the details and matched by the search: a build's with its nickname.</param>
/// <param name="tile">Its name on its tile: a build's designation.</param>
/// <param name="isEmptyChassis">Whether it is a chassis without gear.</param>
internal sealed class ListingNames(string item, string full, string tile, bool isEmptyChassis)
{
    public string Item { get; } = item;
    public string Full { get; } = full;
    public string Tile { get; } = tile;
    public bool IsEmptyChassis { get; } = isEmptyChassis;

    /// <summary>The names of the listing <paramref name="key" />.</summary>
    public static ListingNames Of(Market market, GameItems items, string key)
    {
        if (ListingKeys.Piece(key) is { } chassis)
        {
            var piece = OutfitDebrief.Builds().NameOf(new ChassisPiece(chassis));
            return new ListingNames(chassis, piece, piece, false);
        }

        if (ListingKeys.Variant(key) is { } id && market.FindVariant(id)?.Variant is { } variant)
            return new ListingNames(variant.Chassis, variant.Name, variant.Designation, false);
        var traded = market.Find(key);
        var name = traded?.Name ?? items.Name(key);
        return new ListingNames(key, name, name, traded?.Kind == ContentKind.Vehicle);
    }
}
