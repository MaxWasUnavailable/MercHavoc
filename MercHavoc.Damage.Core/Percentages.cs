using System;

namespace MercHavoc.Damage.Core;

/// <summary>How the mod shows a fraction to the player and in its logs.</summary>
public static class Percentages
{
    /// <summary>
    ///     <paramref name="fraction" /> as a whole percentage rounded down ("55%"), so a part only reads 100% when it is
    ///     whole; the tolerance keeps fractions such as 0.29, stored just below their value, at their own percentage.
    /// </summary>
    public static string Whole(double fraction) => $"{WholeOf(fraction)}%";

    /// <summary>The whole percentage <see cref="Whole" /> shows for <paramref name="fraction" />.</summary>
    public static int WholeOf(double fraction) => (int)Math.Floor(fraction * 100 + 1e-9);
}
