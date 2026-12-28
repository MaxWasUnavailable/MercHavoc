using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Piloting;

namespace MercHavoc.Tests.Piloting;

public class SidestepTests
{
    private const float Tick = 0.02f;
    private const float Speed = 6f;

    private static readonly Vector2 Place = new(10f, 10f);
    private static readonly Vector2 Opponent = new(10f, 46f);

    // Where a vehicle that drives straight at its speed is at each step, standing where there is nowhere to go.
    private static List<Vector2> Drive(Sidestep sidestep, float seconds, Func<Vector2, bool> open)
    {
        var at = Place;
        var way = new List<Vector2>();
        for (var time = 0f; time < seconds; time += Tick)
        {
            if (sidestep.Next(time, at, Place, Opponent, open) is { } to)
                at += Vector2.Normalize(to - at) * Speed * Tick;
            way.Add(at);
        }

        return way;
    }

    [Test]
    public void Next_StepsToBothSidesAcrossTheLineToTheOpponentWithinReachOfThePlace()
    {
        var way = Drive(new Sidestep(1), 20f, _ => true);

        way.Should().OnlyContain(at => Vector2.Distance(at, Place) <= Sidestep.Reach);
        way.Min(at => at.X).Should().BeLessThan(Place.X - 1f);
        way.Max(at => at.X).Should().BeGreaterThan(Place.X + 1f);
        way.Should().OnlyContain(at => Math.Abs(at.Y - Place.Y) < 0.5f);
    }

    [Test]
    public void Next_StandsLongerThanItSteps()
    {
        var way = Drive(new Sidestep(1), 60f, _ => true);

        way.Zip(way.Skip(1)).Count(pair => pair.First == pair.Second).Should().BeGreaterThan(way.Count / 2);
    }

    [Test]
    public void Next_StepsBackWithoutARestWhenPushedOffThePlace()
    {
        var pushed = Place + new Vector2(0f, Sidestep.Reach + 0.5f);

        var to = new Sidestep(1).Next(0f, pushed, Place, Opponent, _ => true);

        Vector2.Distance(to!.Value, Place).Should().BeLessThan(Sidestep.Reach);
    }

    [Test]
    public void Next_StepsOnlyWhereItIsOpen()
    {
        Drive(new Sidestep(1), 20f, at => at.X <= Place.X).Should().OnlyContain(at => at.X <= Place.X);
        Drive(new Sidestep(1), 20f, _ => false).Should().OnlyContain(at => at == Place);
    }

    [Test]
    public void Next_StopsAStepWhoseEndIsNoLongerOpen()
    {
        var sidestep = new Sidestep(1);
        var time = 0f;
        while (sidestep.Next(time, Place, Place, Opponent, _ => true) == null)
            time += Tick;

        sidestep.Next(time + Tick, Place, Place, Opponent, _ => false).Should().BeNull();
        sidestep.Next(time + 2 * Tick, Place, Place, Opponent, _ => true).Should().BeNull();
    }
}
