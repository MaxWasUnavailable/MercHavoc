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
}
