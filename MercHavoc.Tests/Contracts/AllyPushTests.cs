using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

/// <summary>Where the allies of a frontline contract gather and when they drive on.</summary>
public class AllyPushTests
{
    private static readonly Vector2 Assembly = new(0, 0);
    private static readonly Vector2 Gate = new(100, 0);
    private static readonly Vector2 Yard = new(100, 80);
    private static readonly Vector2 Base = new(-30, 0);

    private double _time;

    [SetUp]
    public void SetUp() => _time = 0;

    [Test]
    public void Push_SetsOffOnItsOwnAndWaitsAtTheGate_WhileThePlayersUnitIsIdle()
    {
        var push = Push();

        Run(push, AllyPush.SetOffSeconds - 1, farthest: 1);
        push.Lead.Should().Be(Assembly);
        push.Advances.Should().BeFalse();

        Run(push, 2, farthest: 1);
        push.Advances.Should().BeTrue();

        Run(push, 60, farthest: 1);
        push.Lead.Should().Be(Gate);
        push.Advances.Should().BeFalse();

        Run(push, 120, farthest: 2);
        push.Lead.Should().Be(Gate, "the outfit isn't with them");
    }

    [Test]
    public void Push_SetsOffWithThePlayersUnit()
    {
        var push = Push();

        Run(push, 1, farthest: 1);
        Run(push, 1, farthest: 1, player: Base + new Vector2(AllyPush.PlayerSetsOff + 1, 0));

        push.Advances.Should().BeTrue();
    }

    [Test]
    public void Push_DrivesIntoTheYard_OnceItsStageBeginsAndTheOutfitIsThere()
    {
        var push = Push();
        Run(push, 90, farthest: 1);

        Run(push, 30, farthest: 1, player: Gate);
        push.Lead.Should().Be(Gate, "the stage of the yard hasn't begun");
        Run(push, 30, farthest: 2, player: Gate);

        push.Lead.Should().Be(Yard);
    }

    [Test]
    public void Push_StaysWithItsUnits_WhileTheyFightOrAreBehind()
    {
        var push = Push();
        Run(push, AllyPush.SetOffSeconds + 2, farthest: 1);
        var from = push.Lead;

        Run(push, AllyPush.PatienceSeconds - 1, farthest: 1, engaged: true);
        push.Lead.Should().Be(from);
        Run(push, 5, farthest: 1, units: [from - new Vector2(AllyPush.Together + 1, 0), from - new Vector2(AllyPush.Together + 1, 0), from]);
        push.Lead.Should().Be(from, "two of three are behind");

        Run(push, 5, farthest: 1, units: [from - new Vector2(AllyPush.Together + 1, 0), from, from]);
        push.Lead.X.Should().BeGreaterThan(from.X, "one straggler holds nobody up");
    }

    [Test]
    public void Push_DrivesOn_FromAFightThatGoesNowhere()
    {
        var push = Push();
        Run(push, AllyPush.SetOffSeconds + 2, farthest: 1);
        var from = push.Lead;

        Run(push, AllyPush.PatienceSeconds + 5, farthest: 1, engaged: true);
        push.Lead.X.Should().BeGreaterThan(from.X);

        Run(push, 1, farthest: 1);
        from = push.Lead;
        Run(push, 5, farthest: 1, engaged: true);
        push.Lead.Should().Be(from, "the next fight holds them as long as the first");
    }

    [Test]
    public void Push_TakesTheRouteToAPoint()
    {
        var push = Push();

        Run(push, AllyPush.SetOffSeconds + 5, farthest: 1);

        push.Lead.Y.Should().BeLessThan(-5, "the way to the gate goes round by the south");
    }

    [Test]
    public void Push_StaysAtTheOnlyPointOfItsWay()
    {
        var push = new AllyPush([Gate], (_, to) => [to]);

        Run(push, 120, farthest: 0, player: Gate);

        push.Lead.Should().Be(Gate);
        push.Advances.Should().BeFalse();
    }

    // The way to the gate goes round by the south.
    private static AllyPush Push() =>
        new([Assembly, Gate, Yard], (from, to) => to == Gate ? [from, new Vector2(50, -20), to] : [from, to]);

    // Runs the push for the seconds; units is where they stand, with the lead without them.
    private void Run(AllyPush push, double seconds, int farthest, Vector2? player = null, bool engaged = false, IReadOnlyList<Vector2>? units = null)
    {
        const float step = 0.1f;
        for (var until = _time + seconds; _time < until; _time += step)
            push.Update(_time, step, farthest, (units ?? [push.Lead, push.Lead]).Select(at => new AllyUnit(at, engaged)).ToList(), player ?? Base);
    }
}
