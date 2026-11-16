using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class EnemyForceTests
{
    [Test]
    public void Finite_WithoutOngoingSpawners()
    {
        EnemyForce.Finite(ContractFixtures.Contract(), MissionSpawns.None).Should().BeTrue();
    }

    [Test]
    public void Finite_NotWhileASpawnerIsOngoing()
    {
        EnemyForce.Finite(ContractFixtures.Contract(), new MissionSpawns(["sector 'Sector_0'"])).Should().BeFalse();
    }

    [Test]
    public void Finite_NotWhenTheSpawnersAreUnknown()
    {
        EnemyForce.Finite(ContractFixtures.Contract(), MissionSpawns.Unknown).Should().BeFalse();
    }
}
