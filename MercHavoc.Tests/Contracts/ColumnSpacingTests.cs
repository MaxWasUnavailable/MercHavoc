using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ColumnSpacingTests
{
    [Test]
    public void Throttles_TheFirstDrivesOn_AndTheOthersHoldOrEaseOffBehindTheOneAhead()
    {
        var throttles = ColumnSpacing.Throttles([At(100, remaining: 300), At(90, remaining: 310), At(40, remaining: 360), At(26, remaining: 390), At(14, remaining: 400)]);

        throttles.Should().Equal(1f, 0f, 1f, 0.5f, 0.25f);
    }

    [Test]
    public void Throttles_OrderUnitsByTheWayLeft_AndEqualOnesByTheirPlace()
    {
        ColumnSpacing.Throttles([At(0, remaining: 200), At(2, remaining: 198)]).Should().Equal(0f, 1f);
        ColumnSpacing.Throttles([At(0, remaining: 200), At(0, remaining: 200)]).Should().Equal(1f, 0f);
    }

    [Test]
    public void Throttles_LetUnitsPassAStalledOne()
    {
        ColumnSpacing.Throttles([At(100, remaining: 300) with { Stalled = true }, At(95, remaining: 305), At(90, remaining: 310)])
            .Should().Equal(1f, 1f, 0f);
    }

    [Test]
    public void Throttles_HoldRatherThanCreep()
    {
        ColumnSpacing.Throttles([At(100, remaining: 300), At(88.5f, remaining: 311.5f)]).Should().Equal(1f, 0f);
    }

    // Units of different speeds stacked at the start, each stepping its throttle's share of its speed along the route.
    [Test]
    public void Throttles_SpreadAStackedColumnOut_AndKeepItMoving()
    {
        float[] speeds = [8, 14, 11, 14, 9];
        var way = new float[speeds.Length];

        for (var step = 0; step < 600; step++)
        {
            var throttles = ColumnSpacing.Throttles(way.Select(x => At(x, remaining: 2000 - x)).ToList());
            for (var i = 0; i < way.Length; i++)
                way[i] += speeds[i] * throttles[i] * 0.1f;
        }

        var ordered = way.OrderByDescending(x => x).ToList();
        ordered.Zip(ordered.Skip(1), (ahead, behind) => ahead - behind).Should().OnlyContain(gap => gap >= ColumnSpacing.Hold * 0.9f);
        ordered[^1].Should().BeGreaterThan(300, "nobody holds for good");
    }

    [Test]
    public void Stall_StallsAfterDrivingWithoutGettingAway_AgainAndAgain_UntilItGetsAway()
    {
        var stall = new ColumnStall(20);

        stall.Update(0, Vector2.Zero, 6).Should().BeFalse();
        stall.Update(14, new Vector2(19, 0), 6).Should().BeFalse();
        stall.Update(15, new Vector2(-19, 0), 6).Should().BeTrue("backing off and driving on again gets it nowhere");
        stall.Stalled.Should().BeTrue();
        stall.Update(29, new Vector2(-19, 0), 6).Should().BeFalse();
        stall.Update(30, new Vector2(-19, 0), 6).Should().BeTrue();

        stall.Update(31, new Vector2(20, 0), 6).Should().BeFalse();
        stall.Stalled.Should().BeFalse("it got away");
        stall.Update(45, new Vector2(39, 0), 6).Should().BeFalse("its time and place start afresh");
        stall.Update(46, new Vector2(39, 0), 6).Should().BeTrue();
    }

    [Test]
    public void Stall_PausesWhileTheUnitHolds()
    {
        var stall = new ColumnStall(20);

        stall.Update(0, Vector2.Zero, 6);
        stall.Update(8, Vector2.Zero, 6);
        stall.Update(100, Vector2.Zero, 0);
        stall.Update(106, Vector2.Zero, 6).Should().BeFalse();
        stall.Update(107, Vector2.Zero, 6).Should().BeTrue();
    }

    [Test]
    public void Stall_GivesASlowUnitTheTimeToGetAway()
    {
        var stall = new ColumnStall(20);

        stall.Update(0, Vector2.Zero, 1);
        stall.Update(39, Vector2.Zero, 1).Should().BeFalse();
        stall.Update(40, Vector2.Zero, 1).Should().BeTrue();
        stall.Update(79, Vector2.Zero, 1).Should().BeFalse();
        stall.Update(80, Vector2.Zero, 1).Should().BeTrue();
    }

    [Test]
    public void Stall_TakesASmallDistanceForAUnitThatBacksOffLittle()
    {
        var stall = new ColumnStall(3);

        stall.Away.Should().Be(8);
        stall.Update(0, Vector2.Zero, 1.2f);
        for (var t = 1; t < 60; t++)
            stall.Update(t, new Vector2(t * 1.2f, 0), 1.2f).Should().BeFalse();
    }

    // Vehicles on a line at 6 units a second, those up to blocked never past 200, where they back off 13 units.
    [TestCase(1, 4, 60)]
    [TestCase(2, 4, 120)]
    [TestCase(3, 4, 180)]
    public void AColumn_PassesTheOnesThatAreStuck(int blocked, int count, float within)
    {
        var way = Enumerable.Range(0, count).Select(i => 100f - 20f * i).ToArray();
        var stalls = way.Select(_ => new ColumnStall(20)).ToArray();
        var stuck = way.Select(_ => new StuckWatch(2, 1.5f)).ToArray();
        var backingOff = new float[count];
        var flagged = new bool[count];
        IReadOnlyList<float> throttles = [];

        for (var step = 0; step < within * 50; step++)
        {
            var now = step * 0.02f;
            if (step % 5 == 0)
            {
                throttles = ColumnSpacing.Throttles(way.Select((x, i) => At(x, remaining: 1000 - x) with { Stalled = stalls[i].Stalled }).ToList());
                for (var i = 0; i < count; i++)
                    flagged[i] |= stalls[i].Update(now, new Vector2(way[i], 0), 6 * throttles[i]);
            }

            for (var i = 0; i < count; i++)
            {
                if (now < backingOff[i])
                    way[i] -= 13f / 0.8f * 0.02f;
                else if (throttles[i] > 0f)
                    way[i] = Drive(i, now);
                else
                    stuck[i].Pause();
            }
        }

        way.Skip(blocked).Should().OnlyContain(x => x > 220f);
        flagged.Take(blocked).Should().OnlyContain(f => f);
        flagged.Skip(blocked).Should().OnlyContain(f => !f, "holding behind a stuck one isn't being stuck");

        float Drive(int i, float now)
        {
            var next = way[i] + 6 * throttles[i] * 0.02f;
            var at = i < blocked ? Math.Min(200f, next) : next;
            if (stuck[i].Check(now, at, 0))
                backingOff[i] = now + 0.8f;
            return at;
        }
    }

    private static ColumnUnit At(float x, float remaining) => new(new Vector2(x, 0), remaining, Stalled: false);
}
