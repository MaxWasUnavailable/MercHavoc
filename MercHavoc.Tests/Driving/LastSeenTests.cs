using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class LastSeenTests
{
    private static readonly Vector2 Place = new(10f, 0f);

    [Test]
    public void At_IsWhereItWasSeenLast()
    {
        var seen = new LastSeen(Vector2.Zero);

        seen.Observe(0f, Place, true);
        seen.Observe(1f, null, false);

        seen.At.Should().Be(Place);
        seen.Lost.Should().BeFalse();
    }

    [Test]
    public void Lost_OnceItsPlaceWasInSightWithoutItForAWhile()
    {
        var seen = new LastSeen(Place);

        seen.Observe(0f, null, false);
        seen.Observe(10f, null, true);
        seen.Lost.Should().BeFalse("nobody had looked there before");
        seen.Observe(10f + LastSeen.LostAfter, null, true);
        seen.Lost.Should().BeTrue();
    }

    [Test]
    public void Lost_StartsOverWhenItIsSeenAgain()
    {
        var seen = new LastSeen(Place);

        seen.Observe(0f, null, true);
        seen.Observe(2f, Place, true);
        seen.Observe(LastSeen.LostAfter, null, true);

        seen.Lost.Should().BeFalse();
    }
}
