using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadStayTests
{
    private const float Follow = 12f;

    private readonly SquadStay _stay = new();

    [SetUp]
    public void SetUp() => _stay.Reset();

    [TestCase(true, false, true, 15f, 5f, true)]
    [TestCase(false, false, true, 15f, 5f, false)]
    [TestCase(true, true, true, 15f, 5f, false)]
    [TestCase(true, false, false, 15f, 5f, false)]
    [TestCase(true, false, true, 8f, 5f, false)]
    [TestCase(true, false, true, 31f, 25f, false)]
    public void Step_StartsToStayOnlyWhenHamperedNearItsPlace(bool still, bool inLine, bool hampered, float fromLeader,
        float fromPlace, bool stays) =>
        _stay.Step(still, inLine, hampered, false, fromLeader, fromPlace, Follow).Should().Be(stays);

    [TestCase(true, false, 8f, 20f, true)]
    [TestCase(true, false, 26f, 5f, true)]
    [TestCase(false, false, 8f, 20f, false)]
    [TestCase(true, true, 8f, 20f, false)]
    [TestCase(true, false, 19f, 20f, false)]
    public void Step_NearAnOpponentStaysAnywhereGoodEnough(bool still, bool inLine, float fromLeader, float fromPlace, bool stays) =>
        _stay.Step(still, inLine, false, true, fromLeader, fromPlace, Follow).Should().Be(stays);

    [Test]
    public void Step_StaysUntilTheLeaderMovesOrItIsFarOff()
    {
        _stay.Step(true, false, true, false, 15f, 5f, Follow);

        _stay.Step(true, false, false, false, 20f, 11f, Follow).Should().BeTrue();
        _stay.Step(true, false, false, false, 15f, 13f, Follow).Should().BeFalse("no opponent is near");
        _stay.Step(true, false, false, false, 15f, 5f, Follow).Should().BeFalse("nothing makes it stay again");
    }

    [Test]
    public void Step_NearAnOpponentStaysFurtherFromItsPlace()
    {
        _stay.Step(true, false, false, true, 15f, 13f, Follow).Should().BeTrue();

        _stay.Step(true, false, false, true, 20f, 13f, Follow).Should().BeFalse();
    }

    [Test]
    public void Step_LeavesTheLineOfFire()
    {
        _stay.Step(true, false, false, true, 10f, 15f, Follow).Should().BeTrue();

        _stay.Step(true, true, false, true, 10f, 15f, Follow).Should().BeFalse();
    }

    [Test]
    public void Aside_LeadsOutOfTheLineOfFireOnTheNearerSideAndAwayFromALeaderNearby()
    {
        var lane = new FireLane(Vector2.Zero, new Vector2(40f, 0f), 4f, 0f);

        SquadStay.Aside(new Vector2(20f, -1f), lane, Follow).Should().Be(new Vector2(20f, -4f - SquadStay.Beyond));
        SquadStay.Aside(new Vector2(7f, 1f), lane, Follow).Should().Be(new Vector2(14f, 4f + SquadStay.Beyond));
    }

    [Test]
    public void Aside_GoesStraightAsideWhereDrawingAwayWouldPassTheOpponent()
    {
        var lane = new FireLane(Vector2.Zero, new Vector2(12f, 0f), 4f, 0f);

        SquadStay.Aside(new Vector2(7f, 1f), lane, Follow).Should().Be(new Vector2(7f, 4f + SquadStay.Beyond));
    }
}
