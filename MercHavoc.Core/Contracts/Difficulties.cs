using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Contracts;

/// <summary>How a contract's difficulty is written for the player.</summary>
public static class Difficulties
{
    /// <summary>"D4".</summary>
    public static string Label(int difficulty) => $"D{difficulty}";

    /// <summary>The tone of a difficulty: good up to 2, normal up to 4, a warning up to 6 and an alert above.</summary>
    public static StatusTone Tone(int difficulty) => difficulty switch
    {
        <= 2 => StatusTone.Good,
        <= 4 => StatusTone.Normal,
        <= 6 => StatusTone.Warning,
        _ => StatusTone.Alert
    };
}
