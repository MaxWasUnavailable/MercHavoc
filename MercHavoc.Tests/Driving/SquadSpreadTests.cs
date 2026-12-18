using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadSpreadTests
{
    private const float Spacing = 9f;
    private static readonly Vector2 Leader = new(50f, 80f);
    private static readonly Vector2 Place = new(50f, 68f);

    [Test]
    public void Place_KeepsAPlaceSpacedFromTheOthers()
    {
        SquadSpread.Place(Place, Leader, [Place + new Vector2(10f, 0f), Leader], Spacing, _ => true).Should().Be(Place);
    }

    [Test]
    public void Place_MovesAwayFromAnotherTooNearWhereItIsOpen()
    {
        var other = Place + new Vector2(3f, 0f);

        var spread = SquadSpread.Place(Place, Leader, [other, Leader], Spacing, _ => true);

        Vector2.Distance(spread, other).Should().BeGreaterThan(6f);
        Vector2.Distance(spread, Place).Should().BeLessThanOrEqualTo(Spacing);
        Vector2.Distance(spread, Leader).Should().BeLessThanOrEqualTo(Vector2.Distance(Place, Leader) + Spacing / 4f);
    }

    [Test]
    public void Place_ClosesUpWhereNoPlaceFurtherFromTheOthersIsOpen()
    {
        SquadSpread.Place(Place, Leader, [Place + new Vector2(3f, 0f)], Spacing, point => point == Place).Should().Be(Place);
    }

    [Test]
    public void Place_TakesTheOpenPlaceWhenTheBestIsClosed()
    {
        var other = Place + new Vector2(3f, 0f);

        var spread = SquadSpread.Place(Place, Leader, [other], Spacing, point => point.X < Place.X - 1f);

        spread.X.Should().BeLessThan(Place.X);
        Vector2.Distance(spread, other).Should().BeGreaterThan(3f);
    }
}
