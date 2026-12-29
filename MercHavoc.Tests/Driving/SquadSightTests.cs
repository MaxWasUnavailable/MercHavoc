using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadSightTests
{
    private const float Radius = 60f;

    private bool _walled;
    private SquadSight _sight = null!;

    [SetUp]
    public void SetUp()
    {
        _walled = false;
        _sight = new SquadSight((_, _) => !_walled);
        _sight.Add(Vector2.Zero, Radius);
    }

    [Test]
    public void APlaceNearAnEye_IsInSight_UnlessAWallStandsBetween()
    {
        _sight.Sees(new Vector2(50, 0)).Should().BeTrue();
        _sight.Sees(new Vector2(70, 0)).Should().BeFalse("it is too far off");

        _walled = true;

        _sight.Sees(new Vector2(50, 0)).Should().BeFalse();
    }

    [Test]
    public void APlaceOnThePlayersScreen_IsInSight_HoweverFarAndBehindWalls()
    {
        _walled = true;
        _sight.Screen = (new Vector2(10, 0), new Vector2(80, 45));

        _sight.Sees(new Vector2(85, 40)).Should().BeTrue();
        _sight.Sees(new Vector2(85, 50)).Should().BeFalse("it is above the screen");
    }

    [Test]
    public void Cleared_ItSeesNothing()
    {
        _sight.Screen = (Vector2.Zero, new Vector2(80, 45));

        _sight.Clear();

        _sight.Sees(new Vector2(1, 0)).Should().BeFalse();
    }
}
