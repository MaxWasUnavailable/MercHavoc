using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Squads;

/// <summary>A box of the squad strip, in pixels of the reference screen from its top left.</summary>
public sealed record StripBox(double X, double Y, double Width, double Height)
{
    /// <summary>The right edge.</summary>
    public double Right => X + Width;

    /// <summary>The bottom edge.</summary>
    public double Bottom => Y + Height;
}

/// <summary>A unit's card in the squad strip: its chassis picture on the left, its text beside it.</summary>
public sealed record StripCard(StripBox Card, StripBox Picture, StripBox Text);

/// <summary>
///     The squad strip of the mission HUD, docked to the bottom left of the screen, top to bottom: the player's unit
///     (the larger picture, with a title line and its readout lines), the squad header with the "All" toggle at its
///     end, a card per squadmate, and the row of order buttons. Without squadmates the squad part is left out; without
///     player lines the player's card is.
/// </summary>
public sealed class SquadStripLayout
{
    /// <summary>The space between the strip and the screen's edges.</summary>
    public const double Margin = 16;

    /// <summary>The strip's width.</summary>
    public const double Width = 360;

    /// <summary>The height of a line of text.</summary>
    public const double LineHeight = 22;

    /// <summary>The side of the player's picture box.</summary>
    public const double PlayerPicture = 112;

    /// <summary>The side of a squadmate's picture box.</summary>
    public const double SquadPicture = 60;

    /// <summary>The lines of a squadmate's card: name, order, condition.</summary>
    public const int SquadLines = 3;

    private const double Gap = 10;
    private const double TextGap = 12;
    private const double HeaderHeight = 32;
    private const double AllWidth = 104;
    private const double OrderHeight = 36;

    private SquadStripLayout(StripCard? player, StripBox? header, StripBox? all, IReadOnlyList<StripCard> squadmates, IReadOnlyList<StripBox> orders,
        StripBox bounds)
    {
        Player = player;
        Header = header;
        All = all;
        Squadmates = squadmates;
        Orders = orders;
        Bounds = bounds;
    }

    /// <summary>The player's card, or null without player lines.</summary>
    public StripCard? Player { get; }

    /// <summary>The squad header row, or null without squadmates.</summary>
    public StripBox? Header { get; }

    /// <summary>The "All" toggle at the header's end, or null without squadmates.</summary>
    public StripBox? All { get; }

    /// <summary>A card per squadmate, in order.</summary>
    public IReadOnlyList<StripCard> Squadmates { get; }

    /// <summary>The order buttons from left to right (follow, engage, hold); empty without squadmates.</summary>
    public IReadOnlyList<StripBox> Orders { get; }

    /// <summary>The whole strip.</summary>
    public StripBox Bounds { get; }

    /// <summary>
    ///     The strip on a screen <paramref name="screenHeight" /> high, with the player's card for a title and
    ///     <paramref name="playerLines" /> readout lines (none for null) and <paramref name="squadmates" /> squadmates.
    /// </summary>
    public static SquadStripLayout Of(double screenHeight, int? playerLines, int squadmates)
    {
        var playerHeight = playerLines is { } lines ? Math.Max(PlayerPicture, (lines + 1) * LineHeight) : 0;
        var squadHeight = Math.Max(SquadPicture, SquadLines * LineHeight);
        var parts = new List<double>();
        if (playerLines != null)
            parts.Add(playerHeight);
        if (squadmates > 0)
            parts.AddRange(new[] { HeaderHeight }.Concat(Enumerable.Repeat(squadHeight, squadmates)).Append(OrderHeight));
        var total = parts.Sum() + Gap * Math.Max(0, parts.Count - 1);

        const double x = Margin;
        var y = screenHeight - Margin - total;
        var top = y;

        StripCard? player = null;
        if (playerLines != null)
        {
            player = Card(x, y, playerHeight, PlayerPicture);
            y += playerHeight + Gap;
        }

        if (squadmates == 0)
            return new SquadStripLayout(player, null, null, [], [], new StripBox(x, top, Width, total));

        var header = new StripBox(x, y, Width, HeaderHeight);
        var all = new StripBox(header.Right - AllWidth, y, AllWidth, HeaderHeight);
        y += HeaderHeight + Gap;
        var cards = new List<StripCard>();
        for (var i = 0; i < squadmates; i++)
        {
            cards.Add(Card(x, y, squadHeight, SquadPicture));
            y += squadHeight + Gap;
        }

        var orderWidth = (Width - 2 * Gap) / 3;
        var orders = Enumerable.Range(0, 3).Select(i => new StripBox(x + i * (orderWidth + Gap), y, orderWidth, OrderHeight)).ToList();
        return new SquadStripLayout(player, header, all, cards, orders, new StripBox(x, top, Width, total));
    }

    private static StripCard Card(double x, double y, double height, double picture) =>
        new(new StripBox(x, y, Width, height),
            new StripBox(x, y + (height - picture) / 2, picture, picture),
            new StripBox(x + picture + TextGap, y, Width - picture - TextGap, height));
}
