using System;
using System.Globalization;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Core.Text;

/// <summary>How MercHavoc writes amounts and dates for the player, the same on every screen.</summary>
public static class Formats
{
    /// <summary>"21,450".</summary>
    public static string Amount(int amount) => amount.ToString("#,0", CultureInfo.InvariantCulture);

    /// <summary>"21,450 Scrip".</summary>
    public static string Scrip(int amount) => $"{Amount(amount)} Scrip";

    /// <summary>"+1,250", "-300" or "0".</summary>
    public static string Signed(int amount) => amount.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);

    /// <summary>"Day 37".</summary>
    public static string Day(CalendarDate date) => $"Day {date.Day}";

    /// <summary>"12:05": minutes and seconds.</summary>
    public static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    /// <summary>"1 day" or "3 days".</summary>
    public static string Days(int days) => Count(days, "day");

    /// <summary>"1 mount" or "4 mounts": <paramref name="count" /> of what <paramref name="noun" /> names, whose plural takes an "s".</summary>
    public static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    /// <summary>"×2" for that many of a thing, or empty for one.</summary>
    public static string Times(int count) => count == 1 ? "" : $"×{count}";

    /// <summary>"MG7 ×2" for that many of <paramref name="name" />, or its name alone for one.</summary>
    public static string Counted(string name, int count) => count == 1 ? name : $"{name} {Times(count)}";

    /// <summary>"1 of 3": a part of a set.</summary>
    public static string Share(int part, int whole) => $"{part} of {whole}";

    /// <summary><paramref name="text" /> with its first letter in upper case, for a phrase that starts a line or a label.</summary>
    public static string Capitalised(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

    /// <summary>
    ///     <paramref name="text" />, or as much of its start as <paramref name="fits" /> with "..." after it.
    ///     <paramref name="kept" />, which it starts with, always stays.
    /// </summary>
    public static string Cut(string text, Predicate<string> fits, string kept = "")
    {
        if (fits(text))
            return text;
        for (var length = text.Length - 1; length > kept.Length; length--)
            if (text.Substring(0, length).TrimEnd() + "..." is var cut && fits(cut))
                return cut;
        return kept == "" ? "..." : kept;
    }

    /// <summary>"today", "tomorrow" or "in 3 days".</summary>
    public static string DaysLeft(CalendarDate today, CalendarDate date) => (date.Day - today.Day) switch
    {
        <= 0 => "today",
        1 => "tomorrow",
        var days => $"in {Days(days)}"
    };

    /// <summary>"today", "yesterday" or "3 days ago".</summary>
    public static string DaysAgo(CalendarDate today, CalendarDate date) => (today.Day - date.Day) switch
    {
        <= 0 => "today",
        1 => "yesterday",
        var days => $"{Days(days)} ago"
    };

    /// <summary>
    ///     The name of <paramref name="unit" /> on its tile: the designation of the <paramref name="variant" /> it was built
    ///     as while it is named after that ("Scout Car H-0" for "Scout Car H-0 \"Jalopy\""), else its name.
    /// </summary>
    public static string UnitTileName(UnitInstance unit, Variant? variant) => variant != null && unit.Name == variant.Name ? variant.Designation : unit.Name;

    /// <summary>
    ///     "#3 Creaker", or "#3 Creaker - Badger S-1 \"Scrapheap\"" for a unit built as <paramref name="variant" />; a
    ///     unit named after its variant names it once.
    /// </summary>
    public static string UnitTitle(UnitInstance unit, Variant? variant)
    {
        var title = $"#{unit.Id} {unit.Name}";
        return variant == null || unit.Name == variant.Name ? title : $"{title} - {variant.Name}";
    }
}
