using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadStayTests
{
    private const float Follow = 12f;

    private readonly SquadStay _stay = new();

    [TestCase(true, false, true, 15f, 5f, true)]
    [TestCase(false, false, true, 15f, 5f, false)]
    [TestCase(true, true, true, 15f, 5f, false)]
    [TestCase(true, false, false, 15f, 5f, false)]
    [TestCase(true, false, true, 8f, 5f, false)]
    [TestCase(true, false, true, 31f, 25f, false)]
    public void Step_StartsToStayOnlyWhenHamperedNearItsPlace(bool still, bool threatened, bool hampered, float fromLeader,
        float fromPlace, bool stays)
    {
        _stay.Reset();

        _stay.Step(still, threatened, hampered, fromLeader, fromPlace, Follow).Should().Be(stays);
    }

    [Test]
    public void Step_StaysUntilTheLeaderMovesOrThePlaceIsFarOff()
    {
        _stay.Step(true, false, true, 15f, 5f, Follow);

        _stay.Step(true, false, false, 15f, 5f, Follow).Should().BeTrue();
        _stay.Step(true, false, false, 15f, 13f, Follow).Should().BeFalse();
        _stay.Step(true, false, false, 15f, 5f, Follow).Should().BeFalse();
    }
}
