using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class PicketsTests
{
    [TestCase(new[] { 3 }, 0, new[] { 0 })]
    [TestCase(new[] { 3 }, 1, new[] { 1 })]
    [TestCase(new[] { 3, 3 }, 1, new[] { 1, 0 })]
    [TestCase(new[] { 2, 3 }, 3, new[] { 1, 2 })]
    [TestCase(new[] { 2, 3 }, 9, new[] { 2, 3 })]
    public void Share_GivesEverySquadAPlaceBeforeASecondOne_AndNoneMoreThanItsGroups(int[] groups, int places, int[] taken)
    {
        Pickets.Share(groups, places).Should().Equal(taken);
    }

    [TestCase(1, new[] { 1, 1 }, new[] { 0 })]
    [TestCase(3, new[] { 1, 1 }, new[] { 1 })]
    [TestCase(5, new[] { 1, 1 }, new[] { 3 })]
    [TestCase(6, new[] { 1, 2 }, new[] { 3 })]
    public void Share_SplitsThePatrolsBeforeTheGuards(int places, int[] guards, int[] patrols)
    {
        var taken = Pickets.Share([2, 3], [3], places);

        taken.Guards.Should().Equal(guards);
        taken.Patrols.Should().Equal(patrols);
    }

    [Test]
    public void Split_DealsTheSquadsGroupsOutToGuards()
    {
        var patrol = ForceFixtures.Spawn() with
        {
            Count = 2, Groups = ["line", "assault", "scout"], GroupTags = [null, "marked", null], Order = ForceOrder.Patrol, Tag = "screen"
        };

        var pickets = Pickets.Split(patrol, 2);

        pickets.Select(p => p.Groups).Should().BeEquivalentTo(new[] { new[] { "line", "scout" }, ["assault"] }, o => o.WithStrictOrdering());
        pickets.Select(p => p.GroupTags).Should().BeEquivalentTo(new[] { new string?[] { null, null }, ["marked"] }, o => o.WithStrictOrdering());
        pickets.Should().OnlyContain(p => p.Count == 1 && p.Order == ForceOrder.Guard && p.At.Kind == ForcePlacementKind.Objectives && p.Tag == "screen");
    }

    [Test]
    public void Roster_FieldsThePartsInPlaceOfTheCopy()
    {
        var roster = new ForceRoster(ForceFixtures.Force());
        var start = roster.Start();
        var parts = Pickets.Split(start[0].Spawn, 2);

        var fielded = roster.Split(start[0], parts);

        fielded.Select(c => c.Spawn).Should().Equal(parts);
        roster.Alive.Should().BeEquivalentTo(start.Skip(1).Concat(fielded));
        roster.Alive.Select(c => c.Id).Should().OnlyHaveUniqueItems();
    }
}
