using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class ShortcutTests
{
    [Test]
    public void CastRadius_KeepsAVehicleThatTurnsOnlyWhileMovingTheHullsReachFromObstacles()
    {
        Shortcut.CastRadius(1.65f, 0.85f, turnsInPlace: false, room: 10f).Should().BeApproximately(1.9f, 0.001f);
    }

    [Test]
    public void CastRadius_KeepsAVehicleThatTurnsInPlaceItsHalfWidthFromObstacles()
    {
        Shortcut.CastRadius(3.65f, 1.9f, turnsInPlace: true, room: 10f).Should().BeApproximately(2.15f, 0.001f);
    }

    [Test]
    public void CastRadius_KeepsNoMoreThanTheRoomTheVehicleHasNowButAtLeastItsHalfWidth()
    {
        Shortcut.CastRadius(1.65f, 0.85f, turnsInPlace: false, room: 1.5f).Should().BeApproximately(1.45f, 0.001f);
        Shortcut.CastRadius(1.65f, 0.85f, turnsInPlace: false, room: 0.5f).Should().BeApproximately(1.1f, 0.001f);
    }
}
