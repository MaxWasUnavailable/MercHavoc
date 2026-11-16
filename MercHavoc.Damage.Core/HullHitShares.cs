using System.Collections.Generic;

namespace MercHavoc.Damage.Core;

/// <summary>
///     Which section a hull hit strikes. The hull-share sections of a vehicle split the range [0, 1) into consecutive
///     intervals as wide as their shares; a hit strikes the section whose interval holds its roll, or none past them, so
///     each section takes its share of the hull's hits and one hit strikes at most one section.
/// </summary>
public static class HullHitShares
{
    /// <summary>The result of <see cref="Struck" /> when the hit strikes no section.</summary>
    public const int None = -1;

    /// <summary>The index of the share in <paramref name="shares" /> that <paramref name="roll" /> (in [0, 1)) falls in, or <see cref="None" />.</summary>
    public static int Struck(IReadOnlyList<double> shares, double roll)
    {
        var end = 0.0;
        for (var i = 0; i < shares.Count; i++)
        {
            end += shares[i];
            if (roll < end)
                return i;
        }

        return None;
    }
}
