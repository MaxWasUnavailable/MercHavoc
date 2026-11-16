using System;

namespace MercHavoc.Core.Outfits;

/// <summary>
///     A day on the outfit's calendar, counted from the day it was founded (day 1). Months are
///     <see cref="DaysPerMonth" /> days long; upkeep falls due on the first day of each month after the first.
/// </summary>
public readonly record struct CalendarDate
{
    /// <summary>The length of a month in days.</summary>
    public const int DaysPerMonth = 30;

    /// <summary>Creates the date of day <paramref name="day" />, counted from 1.</summary>
    public CalendarDate(int day)
    {
        if (day < 1)
            throw new ArgumentOutOfRangeException(nameof(day), day, "Days are counted from 1");
        Day = day;
    }

    /// <summary>The founding day.</summary>
    public static CalendarDate First => new(1);

    /// <summary>The day number, counted from 1.</summary>
    public int Day { get; }

    /// <summary>The month the day falls in, counted from 1.</summary>
    public int Month => (Day - 1) / DaysPerMonth + 1;

    /// <summary>The day within its month, from 1 to <see cref="DaysPerMonth" />.</summary>
    public int DayOfMonth => (Day - 1) % DaysPerMonth + 1;

    /// <summary>The first day of the next month.</summary>
    public CalendarDate StartOfNextMonth() => new(Month * DaysPerMonth + 1);

    /// <summary>The date <paramref name="days" /> days later.</summary>
    public CalendarDate AddDays(int days) => new(Day + days);

    /// <inheritdoc />
    public override string ToString() => $"day {Day} (month {Month}, day {DayOfMonth})";
}
