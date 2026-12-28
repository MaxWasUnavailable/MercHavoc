using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Economy;
using MercHavoc.Plugin.Scenarios;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.UI.Native.Hub;
using UnityEngine;

namespace MercHavoc.Plugin.Commands;

/// <summary>
///     The <c>merc market names</c> subcommand: lays out the tile name of everything the market can offer in the menu's font
///     and reports the names that shrink or are cut off and the listings of one kind whose tiles read the same.
/// </summary>
internal static class TileNameCheck
{
    /// <summary>The report over the listings of <paramref name="market" />; it needs the main game menu.</summary>
    public static string Run(Market market)
    {
        if (MenuTabs.Canvas is not { } canvas || canvas == null)
            throw new CommandException("The main game menu isn't loaded.");
        var items = GameItems.Load();
        var page = NativeWidgets.Column(canvas.transform);
        try
        {
            var caption = NativeWidgets.Tile(NativeWidgets.TileGrid(page), null, "", () => { }).Caption;
            NativeWidgets.LayOut((RectTransform)canvas.transform);
            var shown = market.Listings.Select(listing => Shown(listing, ListingNames.Of(market, items, listing.Key))).ToList();
            var cut = shown.Where(name => name.IsCut).ToList();
            var same = shown.GroupBy(name => (name.Kind, name.IsEmptyChassis, name.Text)).Where(group => group.Count() > 1).ToList();
            var lines = new List<string>
            {
                $"{shown.Count} names at {caption.rectTransform.rect.width.ToString("0.#", CultureInfo.InvariantCulture)} wide: " +
                $"{shown.Count(name => name.Size < caption.fontSizeMax)} shrink, {cut.Count} are cut off, {same.Count} read the same"
            };
            lines.AddRange(shown.Where(name => name.Size < caption.fontSizeMax).OrderBy(name => name.Size)
                .Select(name => $"{(name.IsCut ? "cut" : "shrinks")} | {name.Size.ToString("0.#", CultureInfo.InvariantCulture)} | {name.Kind} | {name.Text} | {name.Name} | {name.Key}"));
            lines.AddRange(same.Select(group => $"same | {group.Key.Kind} | {group.Key.Text} | {string.Join(", ", group.Select(name => name.Key))}"));
            return string.Join("\n", lines);

            ShownName Shown(Listing listing, ListingNames names)
            {
                caption.text = names.Tile;
                caption.ForceMeshUpdate(true);
                var text = string.Concat(caption.textInfo.characterInfo.Take(caption.textInfo.characterCount).Select(character => character.character));
                return new ShownName(listing.Key, listing.Kind, names.IsEmptyChassis, names.Tile, text, caption.fontSize, caption.isTextTruncated || text != names.Tile);
            }
        }
        finally
        {
            Object.DestroyImmediate(page.gameObject);
        }
    }

    // A listing's name and what its tile shows of it.
    private sealed class ShownName(string key, ListingKind kind, bool isEmptyChassis, string name, string text, float size, bool isCut)
    {
        public string Key { get; } = key;
        public ListingKind Kind { get; } = kind;
        public bool IsEmptyChassis { get; } = isEmptyChassis;
        public string Name { get; } = name;
        public string Text { get; } = text;
        public float Size { get; } = size;
        public bool IsCut { get; } = isCut;
    }
}
