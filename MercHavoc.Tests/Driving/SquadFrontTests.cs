using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadFrontTests
{
    private static readonly Vector2 North = new(0f, 1f);
    private static readonly Vector2 East = new(1f, 0f);

    private SquadFront _front = null!;
    private Vector2 _leader;
    private float _time;

    [SetUp]
    public void SetUp()
    {
        _front = new SquadFront(Vector2.Zero, North);
        _leader = Vector2.Zero;
        _time = 0f;
    }

    [Test]
    public void Face_ComesRoundToTheLeadersWayOverTheGroundItCovers()
    {
        Walk(East * 6f);
        Off(North).Should().BeInRange(20f, 35f);

        Walk(East * 30f);
        Off(East).Should().BeLessThan(10f);
    }

    [Test]
    public void Face_StaysWhileTheLeaderDrawsBack()
    {
        Walk(North * -10f);

        Off(North).Should().BeLessThan(1f);
    }

    [Test]
    public void Face_TurnsAboutOnceTheLeaderHasWalkedBackPastIt()
    {
        Walk(North * -20f);
        Off(North).Should().BeLessThan(1f);

        Walk(North * -6f);
        Off(-North).Should().BeLessThan(1f);
    }

    [Test]
    public void Face_TurnsToAnOpponentNoFasterThanTheRate()
    {
        Pass(0.5f, new Vector2(40f, 1f));

        Off(North).Should().BeApproximately(0.5f * SquadFront.Rate, 1f);
    }

    [Test]
    public void Face_TurnsAboutAtOnceForAnOpponentBehindIt()
    {
        Pass(0.05f, new Vector2(1f, -40f));

        Off(-North).Should().BeLessThan(1f);
    }

    [Test]
    public void Face_TurnsNoFurtherThanToWithinTheSlackOfTheOpponent()
    {
        Pass(10f, East * 40f);

        Off(East).Should().BeApproximately(SquadFront.Slack, 1f);
        Off(North).Should().BeApproximately(90f - SquadFront.Slack, 1f);
    }

    [Test]
    public void Face_LeavesAnOpponentSlightlyOffAlone()
    {
        Pass(3f, new Vector2(30f, 40f));

        _front.Facing.Should().Be(North);
    }

    [Test]
    public void Face_StaysAsItIsOnceTheOpponentIsLostWhileTheLeaderStands()
    {
        Pass(3f, East * 40f);

        Pass(10f, null);

        Off(East).Should().BeApproximately(SquadFront.Slack, 1f);
    }

    [Test]
    public void Face_TurnsToNoOpponentWhileTheLeaderStands()
    {
        _front.Face(0.5f, _leader, new Vector2(1f, -40f), moves: false);
        _front.Face(1f, _leader, East * 40f, moves: false);

        _front.Facing.Should().Be(North);
    }

    private void Walk(Vector2 way)
    {
        for (var i = 0; i < 100; i++)
        {
            _leader += way / 100f;
            Pass(0.02f, null);
        }
    }

    private void Pass(float seconds, Vector2? threat)
    {
        for (var end = _time + seconds; _time < end; _time += 0.02f)
            _front.Face(_time, _leader, threat, moves: true);
    }

    private float Off(Vector2 way) => MathF.Acos(Math.Clamp(Vector2.Dot(_front.Facing, way), -1f, 1f)) * 180f / MathF.PI;
}
