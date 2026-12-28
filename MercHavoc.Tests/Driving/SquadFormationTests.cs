using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadFormationTests
{
    private const float Distance = 12f;
    private const float MathildeReach = 3.65f;
    private static readonly Vector2 Leader = new(100f, 50f);
    private static readonly Vector2 North = new(0f, 1f);

    [Test]
    public void Slot_PutsTheFirstPairToEitherSideOfTheLeaderAndALittleBehind()
    {
        Close(Offset(0, North), new Vector2(11.4f, -4.2f));
        Close(Offset(1, North), new Vector2(-11.4f, -4.2f));
    }

    [Test]
    public void Slot_PutsEachNextPairFurtherBackAndEveryOtherOneDrawnIn()
    {
        Close(Offset(2, North), new Vector2(7.2f, -15.6f));
        Close(Offset(3, North), new Vector2(-7.2f, -15.6f));
        Close(Offset(4, North), new Vector2(11.4f, -27f));
    }

    [Test]
    public void Slot_SpreadsTheSquadAboutTheFollowDistanceApart()
    {
        var spots = Enumerable.Range(0, 8).Select(i => SquadFormation.Slot(Leader, North, i, Distance)).ToList();

        foreach (var spot in spots)
        {
            Vector2.Distance(spot, Leader).Should().BeGreaterThanOrEqualTo(Distance);
            foreach (var other in spots.Where(o => o != spot))
                Vector2.Distance(spot, other).Should().BeGreaterThanOrEqualTo(Distance * 0.95f);
        }
    }

    [Test]
    public void Slot_TurnsWithTheHeading()
    {
        var east = new Vector2(1f, 0f);
        var offset = Offset(1, North);

        Close(Offset(1, east), new Vector2(offset.Y, -offset.X));
    }

    [Test]
    public void Slot_TakesTheMapsXAxisForNoHeading()
    {
        Close(Offset(0, Vector2.Zero), new Vector2(-4.2f, -11.4f));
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
