using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class MapEnemySurveyTests
{
    // Scene objects: 1 the map's enemy container, 10 a pre-placed group, 20 a spawned group, 25 a unit spawned on its own.
    private static readonly MapUnit Loose = new(2, null, [2, 1]);
    private static readonly MapUnit GroupedA = new(11, 10, [11, 10, 1]);
    private static readonly MapUnit GroupedB = new(12, 10, [12, 10, 1]);
    private static readonly MapUnit Spawned = new(21, 20, [21, 20]);
    private static readonly MapUnit SpawnedAlone = new(25, null, [25]);

    [Test]
    public void Of_ClassesTheUnitsNotSpawnedAsPreplaced()
    {
        var survey = MapEnemySurvey.Of([Loose, GroupedA, GroupedB, Spawned, SpawnedAlone], spawned: [20, 25], targets: []);

        survey.Preplaced.Should().BeEquivalentTo([Loose, GroupedA, GroupedB]);
        survey.Spawned.Should().BeEquivalentTo([Spawned, SpawnedAlone]);
        survey.Targets.Should().BeEmpty();
        survey.RemovalRoots.Should().BeEquivalentTo([2, 10], "a group whose units are all pre-placed goes as a whole");
    }

    [Test]
    public void Of_ClassesTheObjectiveTargetsAndTheUnitsHoldingOrUnderThemAsTargets()
    {
        IReadOnlyList<int> targetInUnit = [40, 11, 10, 1];
        IReadOnlyList<int> targetIsUnit = [2, 1];

        var survey = MapEnemySurvey.Of([Loose, GroupedA, GroupedB, Spawned], spawned: [20], targets: [targetInUnit, targetIsUnit]);

        survey.Targets.Should().BeEquivalentTo([Loose, GroupedA]);
        survey.Preplaced.Should().BeEquivalentTo([GroupedB]);
        survey.RemovalRoots.Should().BeEquivalentTo([12], "the group holds a target unit, so only its other units go");
    }

    [Test]
    public void Of_KeepsAPreplacedGroupHoldingATargetObjectOutsideItsUnits()
    {
        IReadOnlyList<int> targetInGroup = [13, 10, 1];

        var survey = MapEnemySurvey.Of([GroupedA, GroupedB], spawned: [], targets: [targetInGroup]);

        survey.Preplaced.Should().BeEquivalentTo([GroupedA, GroupedB]);
        survey.RemovalRoots.Should().BeEquivalentTo([11, 12], "removing the group would remove the target with it");
    }

    [Test]
    public void Of_ClassesEveryUnitUnderAnObjectiveTargetsObjectAsATarget()
    {
        IReadOnlyList<int> container = [1];

        MapEnemySurvey.Of([Loose, GroupedA, GroupedB], spawned: [], targets: [container]).Preplaced.Should().BeEmpty();
    }
}
