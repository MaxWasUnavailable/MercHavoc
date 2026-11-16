using System.Globalization;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>How the hub writes dates and amounts.</summary>
internal static class HubText
{
    /// <summary>"Month 2, day 7 (day 37)".</summary>
    public static string Date(CalendarDate date) => $"Month {date.Month}, day {date.DayOfMonth} (day {date.Day})";

    /// <summary>"1,250 Scrip".</summary>
    public static string Scrip(int amount) => $"{amount.ToString("N0", CultureInfo.InvariantCulture)} Scrip";

    /// <summary>"+1,250" or "-300".</summary>
    public static string Signed(int amount) => amount.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);
}
