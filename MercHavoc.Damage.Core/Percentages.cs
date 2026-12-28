using System;

namespace MercHavoc.Damage.Core;

/// <summary>How the mod shows a fraction to the player and in its logs.</summary>
public static class Percentages
{
    // Above the error of a fraction of two floats (0.7 comes out as 0.69999999), below any damage a hit deals.
    private const double Tolerance = 1e-6;

    /// <summary>
    ///     <paramref name="fraction" /> as a whole percentage rounded down ("55%"), so a part only reads 100% when it is
    ///     whole. A fraction that is only a float's error below a percentage reads that percentage.
    /// </summary>
    public static string Whole(double fraction) => $"{WholeOf(fraction)}%";

    /// <summary>The whole percentage <see cref="Whole" /> shows for <paramref name="fraction" />.</summary>
    public static int WholeOf(double fraction) => (int)Math.Floor((fraction + Tolerance) * 100);

    /// <summary>
    ///     <paramref name="fraction" /> rounded down to a tenth of a percent, a fraction that <see cref="Whole" /> shows
    ///     as it shows the original.
    /// </summary>
    public static double ToTenth(double fraction) => Math.Floor((fraction + Tolerance) * 1000) / 1000;
}
