using System;
using System.Collections.Generic;
using System.Linq;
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
    private static readonly SquadMover Tank = new(Slot, North, false);
    private static readonly Func<Vector2, bool> Anywhere = _ => true;
    private static readonly IEnumerable<int> Seeds = Enumerable.Range(0, 50);

    private SquadRoam _roam = null!;

    [SetUp]
    public void SetUp() => _roam = new SquadRoam(new Random(7));

    [Test]
    public void Step_DwellsTwoToFiveSecondsAtThePoint()
    {
        var picked = Seeds.Select(seed => new SquadRoam(new Random(seed)))
            .Select(roam => new[] { 1.99f, 2.5f, 4.5f, 5f }.Select(time => PickedBy(roam, time)).ToList())
            .ToList();

        picked.Should().OnlyContain(byTime => !byTime[0] && byTime[3]);
        picked.Should().Contain(byTime => byTime[1]);
        picked.Should().Contain(byTime => !byTime[2]);
    }

    [Test]
    public void Step_PicksPointsWithinTheRadiusOfTheSlotSixOrMoreFromTheVehicle()
    {
        var hops = Seeds.Select(seed =>
        {
            var roam = new SquadRoam(new Random(seed));
            Roam(roam, Walker, Anywhere);
            roam.Offset.Length().Should().BeLessThanOrEqualTo(Radius);
            return Vector2.Distance(Slot + roam.Offset, Walker.Position);
        }).ToList();

        hops.Should().OnlyContain(hop => hop >= 6f);
        hops.Min().Should().BeLessThan(6.5f);
    }

    [Test]
    public void Step_PicksOnlyAllowedPoints()
    {
        foreach (var seed in Seeds)
        {
            var roam = new SquadRoam(new Random(seed));
            Roam(roam, Walker, p => p.X > Slot.X);

            roam.Offset.X.Should().BePositive();
        }
    }

    [Test]
    public void Step_PicksAheadForAVehicleThatCantTurnInPlace()
    {
        foreach (var seed in Seeds)
        {
            var roam = new SquadRoam(new Random(seed));
            Roam(roam, Tank, Anywhere);

            roam.Offset.Y.Should().BePositive();
        }
    }

    [Test]
    public void Step_PicksBehindAVehicleThatCantTurnInPlaceWhenNothingAheadIsAllowed()
    {
        Roam(_roam, Tank, p => p.Y < Slot.Y);

        _roam.Offset.Y.Should().BeNegative();
    }

    [Test]
    public void Step_GoesBackToTheSlotWhenNoPointIsAllowed()
    {
        Roam(_roam, Walker, Anywhere);
        var at = new SquadMover(Slot + _roam.Offset, North, true);

        _roam.Step(100f, Slot, Radius, at, true, Anywhere);
        _roam.Step(105f, Slot, Radius, at, true, _ => false);

        _roam.Offset.Should().Be(Vector2.Zero);
    }

    [Test]
    public void Step_PicksAgainWhenThePointIsntReachedInTwelveSeconds()
    {
        Roam(_roam, Walker, Anywhere);
        var first = _roam.Offset;

        _roam.Step(5f + 11.9f, Slot, Radius, Walker, false, Anywhere);
        _roam.Offset.Should().Be(first);
        _roam.Step(5f + 12f, Slot, Radius, Walker, false, Anywhere);

        _roam.Offset.Should().NotBe(first);
    }

    [Test]
    public void Step_DoesntRoamWithoutARadius()
    {
        _roam.Step(0f, Slot, 0f, Walker, true, Anywhere);
        _roam.Step(5f, Slot, 0f, Walker, true, Anywhere);

        _roam.Offset.Should().Be(Vector2.Zero);
    }

    [Test]
    public void Return_GoesBackToTheSlot()
    {
        Roam(_roam, Walker, Anywhere);

        _roam.Return();

        _roam.Offset.Should().Be(Vector2.Zero);
    }

    // Stands the vehicle at the slot from 0 through 5 seconds, the longest dwell, so the roam picks its first point at 5.
    private static void Roam(SquadRoam roam, SquadMover mover, Func<Vector2, bool> allowed)
    {
        roam.Step(0f, Slot, Radius, mover, true, allowed);
        roam.Step(5f, Slot, Radius, mover, true, allowed);
    }

    // True once a roam whose vehicle stood at the slot from 0 has picked a point at time.
    private static bool PickedBy(SquadRoam roam, float time)
    {
        roam.Step(0f, Slot, Radius, Walker, true, Anywhere);
        if (roam.Offset != Vector2.Zero)
            return true;
        roam.Step(time, Slot, Radius, Walker, true, Anywhere);
        return roam.Offset != Vector2.Zero;
    }
}
