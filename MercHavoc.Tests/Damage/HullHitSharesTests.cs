using FluentAssertions;
using MercHavoc.Damage.Core;

namespace MercHavoc.Tests.Damage;

public class HullHitSharesTests
{
    private static readonly double[] Shares = [0.2, 0.3];

    [TestCase(0.0, 0)]
    [TestCase(0.19, 0)]
    [TestCase(0.2, 1)]
    [TestCase(0.49, 1)]
    public void Struck_PicksTheSectionWhoseShareTheRollFallsIn(double roll, int expected) =>
        HullHitShares.Struck(Shares, roll).Should().Be(expected);

    [Test]
    public void Struck_PicksNoSectionBeyondTheShares() => HullHitShares.Struck(Shares, 0.5).Should().Be(HullHitShares.None);
}
