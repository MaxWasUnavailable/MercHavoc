using System;
using System.Globalization;

namespace MercHavoc.ModMenu.Model;

/// <summary>The range of a setting's numbers, and the values a slider over it stops at.</summary>
/// <param name="min">The lowest number.</param>
/// <param name="max">The highest number.</param>
/// <param name="whole">True for whole numbers only.</param>
internal sealed class SettingRange(object min, object max, bool whole)
{
    // As many as Math.Round takes.
    private const int MaxDecimals = 15;

    private readonly string _minText = Text(min);
    private readonly string _maxText = Text(max);

    /// <summary>The lowest number.</summary>
    public double Min { get; } = Number(min);

    /// <summary>The highest number.</summary>
    public double Max { get; } = Number(max);

    /// <summary>True for whole numbers only.</summary>
    public bool Whole { get; } = whole;

    /// <summary>
    ///     The text of the number the slider's <paramref name="position" /> stands for, rounded to about a hundredth of the
    ///     range; at either end the bound's own.
    /// </summary>
    public string Snap(double position)
    {
        // A slider's positions are floats, so its ends are the bounds rounded to one.
        if ((float)position <= (float)Min)
            return _minText;
        if ((float)position >= (float)Max)
            return _maxText;
        var decimals = Whole ? 0 : Math.Min(MaxDecimals, Math.Max(0, 2 - (int)Math.Floor(Math.Log10(Max - Min))));
        // Adding zero turns a negative zero into a plain one.
        var number = Math.Min(Max, Math.Max(Min, Math.Round(position, decimals))) + 0d;
        return number.ToString(Whole ? "F0" : "0.###############", CultureInfo.InvariantCulture);
    }

    /// <summary>The range as a player reads it.</summary>
    public override string ToString() => $"{_minText} to {_maxText}";

    private static double Number(object bound) => Convert.ToDouble(bound, CultureInfo.InvariantCulture);

    // "R" reads back as the same number; a float's own text can't be used, as ToDouble would show its rounding.
    private static string Text(object bound) =>
        bound is float or double ? ((IFormattable)bound).ToString("R", CultureInfo.InvariantCulture) : Convert.ToString(bound, CultureInfo.InvariantCulture);
}
