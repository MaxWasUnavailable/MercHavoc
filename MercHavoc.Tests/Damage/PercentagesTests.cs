using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class PercentagesTests
{
    [TestCase(0.557, "55%")]
    [TestCase(0.29, "29%")]
    [TestCase(1, "100%")]
    [TestCase(0.004, "0%")]
    public void Whole_RoundsDownToAWholePercentage(double fraction, string text)
    {
        Percentages.Whole(fraction).Should().Be(text);
    }

    [Test]
    public void Whole_ReadsEachPercentageOfAFloatHullAsItself([Values(90f, 137f, 1250f)] float maxHealth)
    {
        for (var percent = 0; percent <= 100; percent++)
            Percentages.WholeOf(maxHealth * (float)(percent / 100.0) / maxHealth).Should().Be(percent);
    }

    [TestCase(0.9999)]
    [TestCase(1249.9f / 1250f)]
    public void Whole_NeverShowsADamagedPartAsWhole(double fraction)
    {
        Percentages.Whole(fraction).Should().Be("99%");
    }
}
