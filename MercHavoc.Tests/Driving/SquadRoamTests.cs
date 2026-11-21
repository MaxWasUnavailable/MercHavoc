using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadRoamTests
{
    private const float Radius = 8f;
    private static readonly Vector2 Slot = new(40f, 20f);
    private static readonly Vector2 North = new(0f, 1f);
    private static readonly SquadMover Walker = new(Slot, North, true);
    private static readonly Func<Vector2, bool> Anywhere = _ => true;

    private SquadRoam _roam = null!;

    [SetUp]
    public void SetUp() => _roam = new SquadRoam(new Random(7));

    [Test]
    public void Step_StaysAtTheSlotUntilTheVehicleStoodThereForADwell()
    {
        _roam.Step(0f, Slot, Radius, Walker, true, Anywhere);
        _roam.Step(SquadRoam.MinDwell - 0.1f, Slot, Radius, Walker, true, Anywhere);
        _roam.Offset.Should().Be(Vector2.Zero);

        _roam.Step(SquadRoam.MaxDwell, Slot, Radius, Walker, true, Anywhere);
        _roam.Offset.Should().NotBe(Vector2.Zero);
    }

    [Test]
    public void Step_PicksPointsWithinTheRadiusOfTheSlotAHopAwayFromTheVehicle()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var roam = new SquadRoam(new Random(seed));
            Roam(roam, Walker, Anywhere);

            roam.Offset.Length().Should().BeLessThanOrEqualTo(Radius);
            Vector2.Distance(Slot + roam.Offset, Walker.Position).Should().BeGreaterThanOrEqualTo(SquadRoam.MinHop);
        }
    }

    [Test]
    public void Step_PicksOnlyAllowedPoints()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var roam = new SquadRoam(new Random(seed));
            Roam(roam, Walker, p => p.X > Slot.X);

            roam.Offset.X.Should().BePositive();
        }
    }

    [Test]
    public void Step_PicksAheadForAVehicleThatCantTurnInPlace()
    {
        var tank = new SquadMover(Slot, North, false);
        for (var seed = 0; seed < 50; seed++)
        {
            var roam = new SquadRoam(new Random(seed));
            Roam(roam, tank, Anywhere);

            roam.Offset.Y.Should().BePositive();
        }
    }

    [Test]
    public void Step_GoesBackToTheSlotWhenNoPointIsAllowed()
    {
        Roam(_roam, Walker, Anywhere);
        var at = new SquadMover(Slot + _roam.Offset, North, true);

        _roam.Step(100f, Slot, Radius, at, true, Anywhere);
        _roam.Step(100f + SquadRoam.MaxDwell, Slot, Radius, at, true, _ => false);

        _roam.Offset.Should().Be(Vector2.Zero);
    }

    [Test]
    public void Step_PicksAgainWhenThePointIsntReachedInTime()
    {
        Roam(_roam, Walker, Anywhere);
        var first = _roam.Offset;

        _roam.Step(SquadRoam.MaxDwell + 1f, Slot, Radius, Walker, false, Anywhere);
        _roam.Offset.Should().Be(first);
        _roam.Step(SquadRoam.MaxDwell + SquadRoam.Timeout, Slot, Radius, Walker, false, Anywhere);

        _roam.Offset.Should().NotBe(first);
    }

    [Test]
    public void Step_DoesntRoamWithoutARadius()
    {
        _roam.Step(0f, Slot, 0f, Walker, true, Anywhere);
        _roam.Step(SquadRoam.MaxDwell, Slot, 0f, Walker, true, Anywhere);

        _roam.Offset.Should().Be(Vector2.Zero);
    }

    [Test]
    public void Return_GoesBackToTheSlot()
    {
        Roam(_roam, Walker, Anywhere);

        _roam.Return();

        _roam.Offset.Should().Be(Vector2.Zero);
    }

    // Stands the vehicle at the slot through a dwell, so the roam picks its first point.
    private static void Roam(SquadRoam roam, SquadMover mover, Func<Vector2, bool> allowed)
    {
        roam.Step(0f, Slot, Radius, mover, true, allowed);
        roam.Step(SquadRoam.MaxDwell, Slot, Radius, mover, true, allowed);
    }
}
