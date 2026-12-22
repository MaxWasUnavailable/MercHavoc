using FluentAssertions;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Outfits;

public class MonthTrackTests
{
    // Today, the track's first and last day.
    [TestCase(1, 1, 31)]
    [TestCase(30, 1, 31)]
    [TestCase(31, 31, 61)]
    [TestCase(60, 31, 61)]
    public void Track_RunsFromTheMonthsFirstDayToTheNextUpkeep(int today, int first, int last)
    {
        var track = new MonthTrack(new CalendarDate(today));

        track.First.Day.Should().Be(first);
        track.Last.Day.Should().Be(last);
        track.ColumnOf(track.First).Should().Be(0);
        track.ColumnOf(track.Last).Should().Be(MonthTrack.Days - 1);
    }

    [Test]
    public void ColumnOf_PutsLaterDaysInOneColumn_AndEarlierOnesNowhere()
    {
        var track = new MonthTrack(new CalendarDate(35));

        track.ColumnOf(new CalendarDate(30)).Should().BeNull();
        track.ColumnOf(new CalendarDate(62)).Should().Be(MonthTrack.Days);
        track.ColumnOf(new CalendarDate(90)).Should().Be(MonthTrack.Days);
    }

    // Three labels: the second overlaps the first, the third fits after the first.
    [Test]
    public void Lanes_StackLabelsThatOverlap_AndReuseALaneThatIsFree()
    {
        MonthTrack.Lanes([(0f, 100f), (50f, 150f), (100f, 200f)]).Should().Equal(0, 1, 0);
        MonthTrack.Lanes([(0f, 100f), (0f, 80f), (0f, 60f)]).Should().Equal(0, 1, 2);
    }
}
