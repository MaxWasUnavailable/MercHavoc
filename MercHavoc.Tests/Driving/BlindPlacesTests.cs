using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class BlindPlacesTests
{
    private static readonly Vector2 Opponent = new(50f, 0f);
    private static readonly Vector2 Place = new(20f, 0f);

    private BlindPlaces _places = null!;

    [SetUp]
    public void SetUp()
    {
        _places = new BlindPlaces();
        _places.Around(Opponent);
    }

    [Test]
    public void See_GivesAPlaceUpOnceAVehicleStoodBlindThereForItsPatience()
    {
        _places.See(1, 0f, Place, true);
        _places.See(1, BlindPlaces.Patience - 0.1f, Place, true);
        _places.Holds(Place).Should().BeFalse();

        _places.See(1, BlindPlaces.Patience, Place, true);

        _places.Holds(Place + Vector2.UnitX).Should().BeTrue();
        _places.Holds(Place + Vector2.UnitX * 8f).Should().BeFalse();
    }

    [Test]
    public void See_StartsAfreshOnceTheVehicleSawItsOpponent()
    {
        _places.See(1, 0f, Place, true);
        _places.See(1, 1.5f, Place, false);
        _places.See(1, 1.6f, Place, true);
        _places.See(1, 3f, Place, true);

        _places.Holds(Place).Should().BeFalse();
    }

    [Test]
    public void Around_ForgetsThePlacesOnceTheOpponentIsElsewhere()
    {
        _places.See(1, 0f, Place, true);
        _places.See(1, BlindPlaces.Patience, Place, true);

        _places.Around(Opponent + Vector2.UnitY * (SquadPositions.Shift - 1f));
        _places.Holds(Place).Should().BeTrue();

        _places.Around(Opponent + Vector2.UnitY * SquadPositions.Shift);
        _places.Holds(Place).Should().BeFalse();
    }
}
