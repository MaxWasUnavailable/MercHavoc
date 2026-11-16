using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class MapClearanceTests
{
    // Scene objects: 1 the map's enemy container, 10 a group in it, 20 the contract mission's objects, 30 another
    // mission's objects.
    private static readonly MapUnit Loose = new(2, null, [2, 1]);
    private static readonly MapUnit GroupedA = new(11, 10, [11, 10, 1]);
    private static readonly MapUnit GroupedB = new(12, 10, [12, 10, 1]);
    private static readonly MapUnit OtherMission = new(31, null, [31, 30]);

    private static MapObjects Objects(IReadOnlyCollection<IReadOnlyList<int>>? targets = null, IReadOnlyCollection<int>? objectiveTargets = null,
        IReadOnlyCollection<int>? unselected = null) =>
        new(targets ?? [], [20], [30], objectiveTargets ?? [], unselected ?? []);

    [Test]
    public void Of_RemovesTheUnitsThatAreNoObjectiveTargets()
    {
        var clearance = MapClearance.Of([Loose, GroupedA, GroupedB], Objects());

        clearance.Removed.Should().BeEquivalentTo([Loose, GroupedA, GroupedB]);
        clearance.Targets.Should().BeEmpty();
        clearance.RemovalRoots.Should().BeEquivalentTo([2, 10], "a group whose units are all removed goes as a whole");
    }

    [Test]
    public void Of_KeepsTheObjectiveTargetsAndTheUnitsHoldingOrUnderThem()
    {
        IReadOnlyList<int> targetInUnit = [40, 11, 10, 1];
        IReadOnlyList<int> targetIsUnit = [2, 1];

        var clearance = MapClearance.Of([Loose, GroupedA, GroupedB], Objects([targetInUnit, targetIsUnit]));

        clearance.Targets.Should().BeEquivalentTo([Loose, GroupedA]);
        clearance.Removed.Should().BeEquivalentTo([GroupedB]);
        clearance.RemovalRoots.Should().BeEquivalentTo([12], "the group holds a target unit, so only its other units go");
        MapClearance.Of([Loose, GroupedA], Objects([[1]])).Removed.Should().BeEmpty("everything under a target object stays");
    }

    [Test]
    public void Of_KeepsAGroupHoldingATargetObjectOutsideItsUnits()
    {
        IReadOnlyList<int> targetInGroup = [13, 10, 1];

        var clearance = MapClearance.Of([GroupedA, GroupedB], Objects([targetInGroup]));

        clearance.Removed.Should().BeEquivalentTo([GroupedA, GroupedB]);
        clearance.RemovalRoots.Should().BeEquivalentTo([11, 12], "removing the group would remove the target with it");
    }

    [Test]
    public void Of_NeverDeactivatesAnObjectCarryingAnObjectiveTarget()
    {
        var clearance = MapClearance.Of([Loose, GroupedA, GroupedB], Objects(objectiveTargets: [10, 2]));

        clearance.RemovalRoots.Should().BeEquivalentTo([11, 12], "the group carries an objective target, so its units go one by one");
        clearance.Left.Should().BeEquivalentTo([Loose], "a unit carrying an objective target can't be put away");
    }

    [Test]
    public void Of_RemovesInactiveUnitsOnlyWhenTheContractMissionActivatesThem()
    {
        var dormant = new MapUnit(5, null, [5, 1], InactiveSelf: [5]);
        var missionUnit = new MapUnit(21, null, [21, 20], InactiveSelf: [20]);
        var waitingInMission = new MapUnit(22, null, [22, 20], InactiveSelf: [22, 20]);

        var clearance = MapClearance.Of([Loose, dormant, missionUnit, waitingInMission, OtherMission], Objects());

        clearance.Removed.Should().BeEquivalentTo([Loose, missionUnit], "the contract mission activates its objects in its Start");
        clearance.Left.Should().BeEquivalentTo([OtherMission]);
    }

    [Test]
    public void Of_LeavesTheUnselectedTargetsOutOfTheSelectedOnes()
    {
        var unselected = new MapUnit(41, null, [41, 40], InactiveSelf: [40]);

        var clearance = MapClearance.Of([Loose, unselected], Objects([[2, 1], [40]], unselected: [40]));

        clearance.Targets.Should().BeEquivalentTo([Loose, unselected]);
        clearance.SelectedTargets.Should().BeEquivalentTo([Loose]);
    }
}
