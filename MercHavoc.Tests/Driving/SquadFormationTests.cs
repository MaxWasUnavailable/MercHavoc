using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadFormationTests
{
    private const float Distance = 12f;
    private static readonly Vector2 Leader = new(100f, 50f);
    private static readonly Vector2 North = new(0f, 1f);

    [Test]
    public void Slot_PutsALoneFollowerBehindTheLeader()
    {
        SquadFormation.Slot(Leader, North, 0, 1, Distance).Should().Be(Leader + new Vector2(0f, -Distance));
    }

    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(8)]
    public void Slot_SpreadsTheSquadAtLeastTheFollowDistanceApart(int slots)
    {
        var spots = Enumerable.Range(0, slots).Select(i => SquadFormation.Slot(Leader, North, i, slots, Distance)).ToList();

        foreach (var spot in spots)
        {
            Vector2.Distance(spot, Leader).Should().BeGreaterThanOrEqualTo(Distance - 0.01f);
            foreach (var other in spots.Where(o => o != spot))
                Vector2.Distance(spot, other).Should().BeGreaterThanOrEqualTo(Distance - 0.01f);
        }
    }

    [Test]
    public void Slot_KeepsTheFirstRingBehindTheLeadersFlanks()
    {
        for (var i = 0; i < 3; i++)
            SquadFormation.Slot(Leader, North, i, 3, Distance).Y.Should().BeLessThan(Leader.Y);
    }

    [Test]
    public void Slot_TurnsWithTheHeading()
    {
        var east = new Vector2(1f, 0f);
        var offset = SquadFormation.Slot(Leader, North, 0, 2, Distance) - Leader;
        var turned = SquadFormation.Slot(Leader, east, 0, 2, Distance) - Leader;

        turned.X.Should().BeApproximately(offset.Y, 0.001f);
        turned.Y.Should().BeApproximately(-offset.X, 0.001f);
    }

    [Test]
    public void Slot_TakesTheMapsXAxisForNoHeading()
    {
        SquadFormation.Slot(Leader, Vector2.Zero, 0, 1, Distance).Should().Be(Leader + new Vector2(-Distance, 0f));
    }

    [Test]
    public void Spots_TryTheSlotThenCloserThenInAColumnBehindTheLeader()
    {
        var slot = SquadFormation.Slot(Leader, North, 0, 3, Distance);

        var spots = SquadFormation.Spots(Leader, North, 0, 3, Distance).ToList();

        spots[0].Should().Be(slot);
        Vector2.Distance(spots[1], Leader).Should().BeApproximately(Distance / 2f, 0.001f);
        spots[2].X.Should().BeApproximately(Leader.X, 0.001f);
        spots[2].Y.Should().BeLessThan(Leader.Y - Distance);
    }

    [Test]
    public void Spots_PutEachSlotsColumnSpotApart()
    {
        var columns = Enumerable.Range(0, 3).Select(i => SquadFormation.Spots(Leader, North, i, 3, Distance).Last()).ToList();

        var behind = SquadFormation.Slot(Leader, North, 1, 3, Distance);
        foreach (var column in columns)
        {
            Vector2.Distance(column, behind).Should().BeGreaterThanOrEqualTo(Distance / 2f);
            foreach (var other in columns.Where(o => o != column))
                Vector2.Distance(column, other).Should().BeGreaterThanOrEqualTo(Distance / 2f);
        }
    }
}
