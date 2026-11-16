using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EnemyVehicleScoreTests
{
    [TestCase(220, 0, 1)]
    [TestCase(360, 0, 2)]
    [TestCase(900, 50, 4)]
    [TestCase(1700, 100, 6)]
    [TestCase(1800, 1, 7)]
    public void Of_GrowsWithTheVehiclesHealthAndArmor(double health, double armor, int score)
    {
        EnemyVehicleScore.Of(health, armor).Should().Be(score);
    }

    [Test]
    public void Of_IsCappedAtTheHighestHiveScore()
    {
        EnemyVehicleScore.Of(2500, 0).Should().Be(8);
    }

    [Test]
    public void Of_IsAtLeastOne()
    {
        EnemyVehicleScore.Of(0, 0).Should().Be(1);
    }
}
