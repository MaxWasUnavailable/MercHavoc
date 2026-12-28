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

    /// <summary>"Day 37 (month 2)".</summary>
    public static string Date(CalendarDate date) => $"{Day(date)} (month {date.Month})";

    /// <summary>"Day 37": the short form of <see cref="Date" />, for date columns.</summary>
    public static string Day(CalendarDate date) => $"Day {date.Day}";

    /// <summary>"12:05": minutes and seconds.</summary>
    public static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    /// <summary>"1 day" or "3 days".</summary>
    public static string Days(int days) => Count(days, "day");

    /// <summary>"1 mount" or "4 mounts": <paramref name="count" /> of what <paramref name="noun" /> names, whose plural takes an "s".</summary>
    public static string Count(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    /// <summary><paramref name="text" /> with its first letter in upper case, for a phrase that starts a line or a label.</summary>
    public static string Capitalised(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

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
    ///     "#3 Creaker", or "#3 Creaker - Badger S-1 \"Scrapheap\"" for a unit built as <paramref name="variant" />; a
    ///     unit named after its variant names it once.
    /// </summary>
    public static string UnitTitle(UnitInstance unit, Variant? variant)
    {
        var title = $"#{unit.Id} {unit.Name}";
        return variant == null || unit.Name == variant.Name ? title : $"{title} - {variant.Name}";
    }
}
