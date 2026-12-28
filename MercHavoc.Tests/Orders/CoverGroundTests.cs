using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;

namespace MercHavoc.Tests.Orders;

public class CoverGroundTests
{
    private const float Range = 52f;
    private const float Leash = 12f;
    private static readonly Vector2 Place = new(40f, 0f);
    private static readonly Vector2 Threat = Vector2.Zero;
    private static readonly Func<Vector2, bool> Anywhere = _ => true;
    private static readonly Func<Vector2, bool> Nowhere = _ => false;

    [Test]
    public void Cover_IsAsNearToTheRangeAsTheLeashAllows()
    {
        var spot = new CoverGround().Cover(new CoverSearch(Place, 0f, Leash, Place, Threat), Range, null, Anywhere, Anywhere)!.Value;

        Vector2.Distance(spot, Threat).Should().BeApproximately(Range, 1f);
        Vector2.Distance(spot, Place).Should().BeLessThanOrEqualTo(Leash + 0.01f);
    }

    [Test]
    public void Cover_IsNoNearerThanThePlace()
    {
        var spot = new CoverGround().Cover(new CoverSearch(Place, 0f, Leash, Place, Threat), 30f, null, Anywhere, Anywhere)!.Value;

        spot.Should().Be(Place);
    }

    [Test]
    public void Cover_IsOutOfTheOpponentsLineOfFireAndInSight()
    {
        var lane = new FireLane(Threat, new Vector2(120f, 0f), 5f, 5f);

        var spot = new CoverGround().Cover(new CoverSearch(Place, 0f, Leash, Place, Threat), Range, lane, Anywhere, at => at.Y < 0f)!.Value;

        lane.Holds(spot).Should().BeFalse();
        spot.Y.Should().BeNegative();
    }

    [Test]
    public void Cover_KeepsClearOfThePlaceItself_WhenAVehicleStandsThere()
    {
        var spot = new CoverGround().Cover(new CoverSearch(Place, 10f, 24f, Place, Threat), 40f, null, Anywhere, Anywhere)!.Value;

        Vector2.Distance(spot, Place).Should().BeGreaterThanOrEqualTo(10f);
    }

    [Test]
    public void Cover_IsKept_WhileItServesAboutAsWell()
    {
        var ground = new CoverGround();
        var search = new CoverSearch(Place, 0f, Leash, Place, Threat);
        var first = ground.Cover(search, Range, null, Anywhere, Anywhere);

        new CoverGround().Cover(search, Range - 4f, null, Anywhere, Anywhere).Should().NotBe(first, "another spot is a little better");
        ground.Cover(search, Range - 4f, null, Anywhere, Anywhere).Should().Be(first);
        ground.Cover(search with { Threat = new Vector2(80f, 0f) }, Range, null, Anywhere, Anywhere).Should().NotBe(first);
    }

    [Test]
    public void FallBack_PrefersGroundTheOpponentDoesntSee()
    {
        var spot = new CoverGround().FallBack(new CoverSearch(Place, 0f, 30f, Place, Threat), Anywhere, at => at.Y < 10f)!.Value;

        spot.Y.Should().BeGreaterThanOrEqualTo(10f);
    }

    [Test]
    public void FallBack_IsAwayFromTheOpponent_WhenItSeesEverything()
    {
        var spot = new CoverGround().FallBack(new CoverSearch(Place, 0f, 30f, Place, Threat), Anywhere, Anywhere)!.Value;

        Vector2.Distance(spot, Threat).Should().BeApproximately(70f, 1f);
    }

    [Test]
    public void WithoutGroundToStandOn_ThereIsNone()
    {
        new CoverGround().FallBack(new CoverSearch(Place, 0f, 30f, Place, Threat), Nowhere, Anywhere).Should().BeNull();
    }
}
