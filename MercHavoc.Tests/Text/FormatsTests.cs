using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Text;

namespace MercHavoc.Tests.Text;

public class FormatsTests
{
    [TestCase(0, "0 Scrip")]
    [TestCase(21450, "21,450 Scrip")]
    [TestCase(-1250000, "-1,250,000 Scrip")]
    public void Scrip_SeparatesThousands(int amount, string expected) => Formats.Scrip(amount).Should().Be(expected);

    [TestCase(1250, "+1,250")]
    [TestCase(-300, "-300")]
    [TestCase(0, "0")]
    public void Signed_ShowsTheSignOfNonZeroAmounts(int amount, string expected) => Formats.Signed(amount).Should().Be(expected);

    [TestCase(5, "Day 5 (month 1)")]
    [TestCase(37, "Day 37 (month 2)")]
    public void Date_NamesTheDayAndItsMonth(int day, string expected) => Formats.Date(new CalendarDate(day)).Should().Be(expected);

    [Test]
    public void Day_IsTheDatesShortForm() => Formats.Day(new CalendarDate(37)).Should().Be("Day 37");

    [TestCase(0, "0:00")]
    [TestCase(65, "1:05")]
    [TestCase(754, "12:34")]
    public void Clock_ShowsMinutesAndSeconds(int seconds, string expected) => Formats.Clock(seconds).Should().Be(expected);

    [TestCase(1, "1 day")]
    [TestCase(3, "3 days")]
    public void Days_IsPluralised(int days, string expected) => Formats.Days(days).Should().Be(expected);

    [TestCase(5, "today")]
    [TestCase(6, "tomorrow")]
    [TestCase(8, "in 3 days")]
    public void DaysLeft_CountsFromToday(int day, string expected) =>
        Formats.DaysLeft(new CalendarDate(5), new CalendarDate(day)).Should().Be(expected);

    [TestCase("left arm destroyed", "Left arm destroyed")]
    [TestCase("", "")]
    public void Capitalised_UpperCasesTheFirstLetter(string text, string expected) => Formats.Capitalised(text).Should().Be(expected);
}
