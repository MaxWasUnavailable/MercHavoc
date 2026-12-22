using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class WayOutTests
{
    private static readonly Vector2 Player = new(300, 300);

    private static readonly IReadOnlyList<Vector2> Ground = new MapExtent(Vector2.Zero, new Vector2(800, 600)).Grid(20, 20);

    [TestCase(700, 300, 500, 300, TestName = "On the way to a far delivery point")]
    [TestCase(300, 420, 300, 500, TestName = "Beyond a delivery point nearer than that")]
    public void Ahead_IsThatFarFromThePlayerTowardTheDelivery(float x, float y, float expectedX, float expectedY) =>
        WayOut.Ahead(Player, new Vector2(x, y), 200).Should().Be(new Vector2(expectedX, expectedY));

    [Test]
    public void Ahead_IsThePlayersPlaceOnTheDeliveryPoint() => WayOut.Ahead(Player, Player, 200).Should().Be(Player);

    [Test]
    public void Entry_LiesBetweenThePlayerAndTheDeliveryOutOfThePlayersSight()
    {
        var delivery = new Vector2(700, 300);

        var entry = WayOut.Entry(Ground, Player, delivery, [], _ => true)!.Value;

        Vector2.Distance(entry, Player).Should().BeInRange(SpawnSites.MinPlayerDistance, SpawnSites.MinPlayerDistance + 20);
        Vector2.Distance(entry, delivery).Should().BeLessThan(Vector2.Distance(Player, delivery) - 150);
    }

    [Test]
    public void Entry_IsTheNextClearSpotApartFromTheUnitsStanding()
    {
        var delivery = new Vector2(700, 300);
        var first = WayOut.Entry(Ground, Player, delivery, [], _ => true)!.Value;

        var beside = WayOut.Entry(Ground, Player, delivery, [first], _ => true)!.Value;
        var clear = WayOut.Entry(Ground, Player, delivery, [], spot => spot != first)!.Value;

        Vector2.Distance(beside, first).Should().BeInRange(WayOut.Spacing, WayOut.Spacing + 20);
        clear.Should().NotBe(first);
        new[] { beside, clear }.Should().OnlyContain(s => Vector2.Distance(s, Player) >= SpawnSites.MinPlayerDistance);
    }

    [Test]
    public void Entry_IsNoneWithoutClearGround() => WayOut.Entry(Ground, Player, new Vector2(700, 300), [], _ => false).Should().BeNull();
}
