using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadRearTests
{
    private const float Distance = 12f;
    private const float Spacing = 6f;
    private static readonly Vector2 Leader = new(100f, 50f);
    private static readonly Vector2 North = new(0f, 1f);

    [Test]
    public void Depth_PutsTheBlockASpacingBehindTheDeepestKeptPlaceAndAtLeastTheFollowDistance()
    {
        var slot0 = SquadFormation.Slot(Leader, North, 0, Distance);
        var slot1 = SquadFormation.Slot(Leader, North, 1, Distance);

        SquadRear.Depth(Leader, North, [], Distance, Spacing).Should().Be(Distance);
        SquadRear.Depth(Leader, North, [slot0, slot1], Distance, Spacing).Should().BeApproximately(18f, 0.001f);
        SquadRear.Depth(Leader, North, [slot1], Distance, Spacing).Should().Be(Distance);
        SquadRear.Depth(Leader, North, [SquadFormation.Column(Leader, North, 2, Distance, 1f)], Distance, Spacing).Should().BeApproximately(30f, 0.001f);
    }

    [Test]
    public void Gap_KeepsTheFirstRowOutOfReachOfAMemberHoldingIt()
    {
        SquadRear.Gap(Spacing, 1f, 1f).Should().Be(Spacing);
        SquadRear.Gap(Spacing, 3.65f, 1.45f).Should().BeApproximately(9.1f, 0.001f);
    }

    [Test]
    public void Place_LaysTheBlockInRowsOfTwoBehindTheLeaderAndALoneLastPlaceOnItsTrack()
    {
        Close(Offset(0, 3, false), new Vector2(-3f, -18f));
        Close(Offset(1, 3, false), new Vector2(3f, -18f));
        Close(Offset(2, 3, false), new Vector2(0f, -24f));
        Close(Offset(0, 1, false), new Vector2(0f, -18f));
    }

    [Test]
    public void Place_FilesTheBlockOneBehindAnotherWhileTheSquadFiles()
    {
        Close(Offset(0, 3, true), new Vector2(0f, -18f));
        Close(Offset(2, 3, true), new Vector2(0f, -30f));
    }

    [Test]
    public void Heading_TurnsBehindAwayFromTheThreatWhileTheSquadEngages()
    {
        SquadRear.Heading(North, Leader, null).Should().Be(North);
        SquadRear.Heading(North, Leader, Leader + new Vector2(40f, 0f)).Should().Be(new Vector2(-40f, 0f));
    }

    [Test]
    public void Engaged_HaltsShortOfAPlaceNearerTheThreatAndElseTakesIt()
    {
        var threat = Leader + North * 40f;
        var at = Leader - North * 30f;

        SquadRear.Engaged(Leader - North * 18f, at, threat, null, 2f).Should().BeNull();
        SquadRear.Engaged(Leader - North * 40f, at, threat, null, 2f).Should().Be(Leader - North * 40f);
    }

    [Test]
    public void Engaged_KeepsOutOfTheFireLane()
    {
        var threat = Leader + North * 40f;
        var lane = new FireLane(Leader, Leader - North * 60f, 4f, 10f);
        var at = Leader - North * 30f;

        var to = SquadRear.Engaged(Leader - North * 18f, at, threat, lane, 2f);

        to.Should().NotBeNull();
        lane.Holds(to!.Value).Should().BeFalse();
        to.Value.Y.Should().BeApproximately(at.Y, 0.001f);
    }

    [Test]
    public void Behind_StandsWithinItsDistanceAndElseWalksToItOnItsSide()
    {
        SquadRear.Behind(Vector2.Zero, new Vector2(-10f, 0f), 12f, (_, _) => true).Should().Be(new Vector2(-10f, 0f));
        SquadRear.Behind(Vector2.Zero, new Vector2(0f, -30f), 12f, (_, _) => true).Should().Be(new Vector2(0f, -12f));
    }

    [Test]
    public void Behind_HeadsForTheOneAheadWhileAWallStandsBetween()
    {
        SquadRear.Behind(Vector2.Zero, new Vector2(-10f, 0f), 12f, (_, _) => false).Should().Be(Vector2.Zero);
        SquadRear.Behind(Vector2.Zero, new Vector2(-5f, 0f), 12f, (_, _) => false).Should().Be(new Vector2(-5f, 0f));
        SquadRear.Behind(Vector2.Zero, new Vector2(0f, -30f), 12f, (_, to) => to.Y < -20f).Should().Be(Vector2.Zero);
    }

    private static Vector2 Offset(int place, int count, bool files) => SquadRear.Place(Leader, North, place, count, 18f, Spacing, files) - Leader;

    private static void Close(Vector2 actual, Vector2 expected)
    {
        actual.X.Should().BeApproximately(expected.X, 0.001f);
        actual.Y.Should().BeApproximately(expected.Y, 0.001f);
    }
}
