using System;

namespace MercHavoc.Core.Scenarios;

/// <summary>The bounds of the numbers content files change values by. A number out of bounds, or not a number, is invalid.</summary>
public static class ContentNumber
{
    /// <summary>The largest factor.</summary>
    public const double MaxFactor = 100;

    /// <summary>The largest percentage, which multiplies a value by <see cref="MaxFactor" />.</summary>
    public const double MaxPercent = (MaxFactor - 1) * 100;

    /// <summary>The largest amount added or taken.</summary>
    public const double MaxAmount = 10000;

    /// <summary>True for a factor above 0 and at most <see cref="MaxFactor" />.</summary>
    public static bool IsFactor(double factor) => factor is > 0 and <= MaxFactor;

    /// <summary>True for a percentage other than 0 that multiplies a value by a valid factor: above -100 and at most <see cref="MaxPercent" />.</summary>
    public static bool IsPercent(double percent) => percent != 0 && IsFactor(1 + percent / 100);

    /// <summary>True for an amount other than 0, at most <see cref="MaxAmount" /> either way.</summary>
    public static bool IsAmount(double amount) => amount != 0 && Math.Abs(amount) <= MaxAmount;
}
