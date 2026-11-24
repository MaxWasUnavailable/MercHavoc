using System;

namespace MercHavoc.Core.Traits;

/// <summary>
///     Rounds a scaled weapon or module stat to <see cref="Digits" /> significant digits, so the game's stat panel, which
///     prints raw floats, shows "0.88" for 0.88000001. Float noise starts at the seventh digit; a rounded stat differs from
///     the exact one by at most 0.005%, far below anything a player can feel.
/// </summary>
public static class StatRounding
{
    /// <summary>The significant digits a scaled stat keeps.</summary>
    public const int Digits = 5;

    /// <summary><paramref name="value" /> rounded to <see cref="Digits" /> significant digits; zero and non-finite values as they are.</summary>
    public static double Round(double value)
    {
        if (value == 0 || !double.IsFinite(value))
            return value;
        var decimals = Digits - 1 - (int)Math.Floor(Math.Log10(Math.Abs(value)));
        if (decimals > 15)
            return value;
        if (decimals >= 0)
            return Math.Round(value, decimals);
        var unit = Math.Pow(10, -decimals);
        return Math.Round(value / unit) * unit;
    }
}
