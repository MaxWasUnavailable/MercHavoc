using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadFormationTests
{
    private const float Distance = 12f;
    private const float Side = 10.3923f; // 12 · sin 60°
    private const float MathildeReach = 3.65f;
    private static readonly Vector2 Leader = new(100f, 50f);
    private static readonly Vector2 North = new(0f, 1f);

    [Test]
    public void Slot_PutsTheFirstMemberStraightBehindTheLeader()
    {
        Offset(0, North).Should().Be(new Vector2(0f, -12f));
    }

    [Test]
    public void Slot_PutsTheNextTwoOnEitherSideOfTheFirst()
    {
        Close(Offset(1, North), new Vector2(-Side, -6f));
        Close(Offset(2, North), new Vector2(Side, -6f));
    }

    [Test]
    public void Slot_FillsARingOfFiveBeforeTheNextRingAtTwiceTheDistance()
    {
        Close(Offset(3, North), new Vector2(-Side, 6f));
        Close(Offset(4, North), new Vector2(Side, 6f));
        Close(Offset(5, North), new Vector2(0f, -24f));
    }

    [Test]
    public void Slot_SpreadsTheSquadAtLeastTheFollowDistanceApart()
    {
        var spots = Enumerable.Range(0, 8).Select(i => SquadFormation.Slot(Leader, North, i, Distance)).ToList();

        foreach (var spot in spots)
        {
            Vector2.Distance(spot, Leader).Should().BeGreaterThanOrEqualTo(Distance - 0.01f);
            foreach (var other in spots.Where(o => o != spot))
                Vector2.Distance(spot, other).Should().BeGreaterThanOrEqualTo(Distance - 0.01f);
        }
    }

    [Test]
    public void Slot_TurnsWithTheHeading()
    {
        var east = new Vector2(1f, 0f);
        var offset = Offset(1, North);
        var turned = Offset(1, east);

        Close(turned, new Vector2(offset.Y, -offset.X));
    }

    [Test]
    public void Slot_TakesTheMapsXAxisForNoHeading()
    {
        Offset(0, Vector2.Zero).Should().Be(new Vector2(-12f, 0f));
    }

    [Test]
    public void Column_FilesBehindTheLeaderHalfTheFollowDistanceApartForNarrowHulls()
    {
        var column = Enumerable.Range(0, 3).Select(i => SquadFormation.Column(Leader, North, i, Distance, 1f) - Leader).ToList();

        Close(column[0], new Vector2(0f, -12f));
        Close(column[1], new Vector2(0f, -18f));
        Close(column[2], new Vector2(0f, -24f));
    }

    [Test]
    public void Column_FilesWideHullsTwoReachesAndTheGiveWayMarginApart()
    {
        var column = Enumerable.Range(0, 3).Select(i => SquadFormation.Column(Leader, North, i, Distance, MathildeReach) - Leader).ToList();

        SquadFormation.FileSpacing(Distance, MathildeReach).Should().BeApproximately(9.3f, 0.001f);
        Close(column[0], new Vector2(0f, -12f));
        Close(column[1], new Vector2(0f, -21.3f));
        Close(column[2], new Vector2(0f, -30.6f));
    }

    private static Vector2 Offset(int slot, Vector2 heading) => SquadFormation.Slot(Leader, heading, slot, Distance) - Leader;

    private static void Close(Vector2 actual, Vector2 expected)
    {
        actual.X.Should().BeApproximately(expected.X, 0.001f);
        actual.Y.Should().BeApproximately(expected.Y, 0.001f);
    }
}
