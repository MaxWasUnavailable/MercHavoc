using System;

namespace MercHavoc.Common.Units;

/// <summary>A damage value multiplied by a damage factor.</summary>
public static class DamageFactor
{
    /// <summary><paramref name="damage" /> times <paramref name="factor" />.</summary>
    public static float Scale(float damage, double factor) => (float)(damage * factor);

    /// <summary>
    ///     Whole-number <paramref name="damage" /> times <paramref name="factor" />, rounded half away from zero and at least
    ///     1; damage that isn't positive is left as it is.
    /// </summary>
    public static int ScaleWhole(int damage, double factor) =>
        damage <= 0 ? damage : Math.Max(1, (int)Math.Round(damage * factor, MidpointRounding.AwayFromZero));
}
