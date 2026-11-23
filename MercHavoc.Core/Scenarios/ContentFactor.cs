namespace MercHavoc.Core.Scenarios;

/// <summary>The multipliers content files give, as factors or as percentages that change a value.</summary>
public static class ContentFactor
{
    /// <summary>The largest factor content can give.</summary>
    public const double Max = 100;

    /// <summary>The largest percentage content can give, which multiplies a value by <see cref="Max" />.</summary>
    public const double MaxPercent = (Max - 1) * 100;

    /// <summary>True for a factor above 0 and at most <see cref="Max" />; false for one that isn't a number.</summary>
    public static bool IsValid(double factor) => factor is > 0 and <= Max;

    /// <summary>True for a percentage other than 0 that multiplies a value by a valid factor: above -100 and at most <see cref="MaxPercent" />.</summary>
    public static bool IsValidPercent(double percent) => percent != 0 && IsValid(1 + percent / 100);
}
