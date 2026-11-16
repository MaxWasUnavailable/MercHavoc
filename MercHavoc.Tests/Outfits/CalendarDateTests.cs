using FluentAssertions;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Outfits;

public class CalendarDateTests
{
    [TestCase(1, 1, 1)]
    [TestCase(30, 1, 30)]
    [TestCase(31, 2, 1)]
    [TestCase(95, 4, 5)]
    public void Day_MapsToMonthAndDayOfMonth(int day, int month, int dayOfMonth)
    {
        var date = new CalendarDate(day);

        date.Should().BeEquivalentTo(new { Month = month, DayOfMonth = dayOfMonth });
    }

    [Test]
    public void ToString_ShowsDayAndMonth() => new CalendarDate(45).ToString().Should().Be("day 45 (month 2, day 15)");
}
