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
    public void Depth_PutsTheBlockASpacingBehindTheDeepestKeptPlaceOrTheFollowDistance()
    {
        var beside = SquadFormation.Slot(Leader, North, 0, Distance);
        var behind = SquadFormation.Slot(Leader, North, 2, Distance);

        SquadRear.Depth(Leader, North, [], Distance, Spacing).Should().Be(Distance);
        SquadRear.Depth(Leader, North, [beside, behind], Distance, Spacing).Should().BeApproximately(21.6f, 0.001f);
        SquadRear.Depth(Leader, North, [beside], Distance, Spacing).Should().Be(Distance + Spacing);
        SquadRear.Depth(Leader, North, [SquadFormation.Column(Leader, North, 2, Distance, 1f)], Distance, Spacing).Should().BeApproximately(30f, 0.001f);
    }

    [Test]
    public void Spacing_KeepsEscortsAClearSpacingScaledWithTheirSize()
    {
        SquadRear.Spacing(Distance, 1.45f).Should().Be(Distance);
        SquadRear.Spacing(Distance, 3.65f).Should().BeApproximately(13.3f, 0.001f);
    }

    [Test]
    public void Gap_KeepsTheFirstRowOutOfReachOfAMemberHoldingIt()
    {
        SquadRear.Gap(Distance, 1f, 1f).Should().BeApproximately(9.6f, 0.001f);
        SquadRear.Gap(Distance, 3.65f, 1.45f).Should().BeApproximately(9.6f, 0.001f);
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
    public void BeyondArc_KeepsTheFirstRowAGapOutsideTheEngagingArc()
    {
        SquadRear.BeyondArc(30f, 30f, 9.6f).Should().BeApproximately(9.6f, 0.001f);
        SquadRear.BeyondArc(5f, 12f, 9.6f).Should().BeApproximately(16.6f, 0.001f);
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
