using System;

namespace MercHavoc.Core.Squads;

/// <summary>Where the tac map goes on the reference screen and how large it is.</summary>
/// <param name="Scale">The pixels of the reference screen a unit of the world takes.</param>
/// <param name="X">The left edge of the legend, which the map stands beside.</param>
/// <param name="Y">The top edge of both.</param>
public readonly record struct TacMapFit(double Scale, double X, double Y);

/// <summary>
///     The tac map's window on the reference screen: the legend and, right of it, a header over the map, as large as fits
///     between the squad strip and the radar, below the contract tab and above the weapon rows, up to <see cref="MostScale" />.
///     Only a map that would be smaller than <see cref="LegibleScale" /> below the comms box goes further up, as far left of
///     the box as the squad strip lets it.
/// </summary>
public static class TacMapLayout
{
    /// <summary>The most pixels a unit of the world takes.</summary>
    public const double MostScale = 2;

    /// <summary>The pixels a unit of the world takes on a map that goes further up than <see cref="UsualTop" />, if there is room.</summary>
    public const double LegibleScale = 1.5;

    /// <summary>The height of the header over the map.</summary>
    public const double HeaderHeight = 25;

    /// <summary>The bottom edge of the room for the map.</summary>
    public const double Bottom = 905;

    /// <summary>The room kept at the right for the radar.</summary>
    public const double RadarSide = 226;

    /// <summary>The room at the right that the comms box and the radar beside it take.</summary>
    public const double CommsSide = 722;

    /// <summary>The room between the squad strip and the legend.</summary>
    public const double StripGap = 16;

    /// <summary>The top edge of a map with room for it there: where the game has it, below the comms box.</summary>
    public const double UsualTop = 225;

    private const double Top = 56;
    private const double Left = SquadStripLayout.Margin + SquadStripLayout.Width + StripGap;

    /// <summary>
    ///     The window of a map <paramref name="width" /> by <paramref name="height" /> units with a legend
    ///     <paramref name="legend" /> wide, in the middle of its room on a screen <paramref name="screenWidth" /> wide.
    /// </summary>
    public static TacMapFit Fit(double width, double height, double legend, double screenWidth)
    {
        var room = screenWidth - RadarSide - Left;
        var tall = Math.Max((Bottom - UsualTop - HeaderHeight) / height, Math.Min(LegibleScale, (Bottom - Top - HeaderHeight) / height));
        var scale = Math.Min(MostScale, Math.Min((room - legend) / width, tall));
        var top = Math.Min(UsualTop, Bottom - HeaderHeight - height * scale);
        var spare = room - legend - width * scale;
        var beside = top < UsualTop ? Math.Max(0, spare - (CommsSide - RadarSide)) : spare;
        return new TacMapFit(scale, Left + Math.Min(spare / 2, beside), top);
    }
}