using System.Collections.Generic;

namespace MercHavoc.Core.Outfits;

/// <summary>
///     The days of <paramref name="today" />'s month as a row of columns, up to the next month's first day, when upkeep
///     falls due; one more column holds every later day.
/// </summary>
public sealed class MonthTrack(CalendarDate today)
{
    /// <summary>The number of columns with a day of their own, which is the index of the column of later days.</summary>
    public const int Days = CalendarDate.DaysPerMonth + 1;

    /// <summary>The month's first day.</summary>
    public CalendarDate First { get; } = new((today.Month - 1) * CalendarDate.DaysPerMonth + 1);

    /// <summary>The next month's first day.</summary>
    public CalendarDate Last { get; } = today.StartOfNextMonth();

    /// <summary>The column of <paramref name="date" />, counted from 0; null for a day before the month.</summary>
    public int? ColumnOf(CalendarDate date) =>
        date.Day < First.Day ? null : date.Day > Last.Day ? Days : date.Day - First.Day;

    /// <summary>
    ///     The lane of each of <paramref name="spans" />, counted from 0: the first in which it overlaps none of the spans
    ///     before it.
    /// </summary>
    public static IReadOnlyList<int> Lanes(IEnumerable<(float From, float To)> spans)
    {
        var lanes = new List<List<(float From, float To)>>();
        var assigned = new List<int>();
        foreach (var span in spans)
        {
            var lane = lanes.FindIndex(taken => taken.TrueForAll(other => span.From >= other.To || span.To <= other.From));
            if (lane < 0)
            {
                lane = lanes.Count;
                lanes.Add([]);
            }

            lanes[lane].Add(span);
            assigned.Add(lane);
        }

        return assigned;
    }
}
