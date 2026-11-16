using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EnemyForceTests
{
    private static readonly Contract WithForce = ContractFixtures.Contract() with { Force = ForceFixtures.Force() };
    private static readonly MissionEnemies Arriving = new(["sector 'Sector_0'"], 0);

    [Test]
    public void Finite_WithAFiniteForceAndNothingArriving()
    {
        EnemyForce.Finite(WithForce, MissionEnemies.Cleared).Should().BeTrue();
    }

    [Test]
    public void Finite_NeverWithoutAForce()
    {
        EnemyForce.Finite(ContractFixtures.Contract(), MissionEnemies.Cleared).Should().BeFalse();
    }

    [Test]
    public void Finite_NotWhileEnemiesAreArriving()
    {
        EnemyForce.Finite(WithForce, Arriving).Should().BeFalse();
    }

    [Test]
    public void Finite_NotWithAForceThatIsntFinite()
    {
        EnemyForce.Finite(WithForce with { Force = ForceFixtures.Force(times: null) }, MissionEnemies.Cleared).Should().BeFalse();
    }

    [Test]
    public void Finite_NotWhenTheEnemiesAreUnknown()
    {
        EnemyForce.Finite(WithForce, MissionEnemies.Unknown).Should().BeFalse();
    }

    [Test]
    public void AreaSafe_WithAFiniteForceAndNoEnemyLeft()
    {
        EnemyForce.AreaSafe(WithForce, MissionEnemies.Cleared).Should().BeTrue();
    }

    [TestCase(1)]
    [TestCase(null)]
    public void AreaSafe_NotWhileEnemiesMayBeAlive(int? alive)
    {
        EnemyForce.AreaSafe(WithForce, MissionEnemies.Cleared with { Alive = alive }).Should().BeFalse();
    }

    [Test]
    public void AreaSafe_NotWhileEnemiesAreArriving()
    {
        EnemyForce.AreaSafe(WithForce, Arriving).Should().BeFalse();
    }
}
