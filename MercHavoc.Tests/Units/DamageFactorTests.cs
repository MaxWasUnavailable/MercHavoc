using FluentAssertions;
using MercHavoc.Common.Units;

namespace MercHavoc.Tests.Units;

public class DamageFactorTests
{
    [Test]
    public void Scale_MultipliesTheDamage()
    {
        DamageFactor.Scale(20f, 0.14).Should().BeApproximately(2.8f, 0.0001f);
    }

    [Test]
    public void ScaleWhole_RoundsAwayFromZeroAndKeepsAtLeastOne()
    {
        DamageFactor.ScaleWhole(25, 0.14).Should().Be(4);
        DamageFactor.ScaleWhole(30, 0.15).Should().Be(5);
        DamageFactor.ScaleWhole(5, 0.1).Should().Be(1);
    }

    [Test]
    public void ScaleWhole_LeavesDamageThatIsntPositiveAlone()
    {
        DamageFactor.ScaleWhole(0, 0.14).Should().Be(0);
        DamageFactor.ScaleWhole(-3, 0.14).Should().Be(-3);
    }
}
