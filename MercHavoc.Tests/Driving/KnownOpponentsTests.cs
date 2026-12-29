using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class KnownOpponentsTests
{
    private static readonly Vector2 Gate = new(40, 0);
    private static readonly Vector2 Yard = new(90, 0);

    private readonly HashSet<string> _outOfTheFight = [];
    private KnownOpponents<string> _known = null!;

    [SetUp]
    public void SetUp()
    {
        _outOfTheFight.Clear();
        _known = new KnownOpponents<string>(opponent => !_outOfTheFight.Contains(opponent));
    }

    [Test]
    public void AnOpponentNobodySaw_IsntKnown()
    {
        Observe(0f, false);

        _known.Nearest(Vector2.Zero, 150f).Should().BeNull();
        _known.At("tank").Should().BeNull();
    }

    [Test]
    public void AnOpponentOutOfSight_StaysKnownWhereItWasLastSeen()
    {
        Observe(0f, true, ("tank", Gate));
        _known.Sees("tank").Should().BeTrue();
        Observe(60f, false);
        Observe(60f + LastSeen.LostAfter, false);

        _known.Sees("tank").Should().BeFalse();
        _known.Nearest(Vector2.Zero, 150f).Should().Be("tank");
        _known.At("tank").Should().Be(Gate);
    }

    [Test]
    public void AnOpponentGoneFromItsPlace_IsForgotten_UntilItIsSeenAgain()
    {
        Observe(0f, true, ("tank", Gate));
        Observe(1f, true);
        Observe(1f + LastSeen.LostAfter, true);
        _known.At("tank").Should().BeNull();

        Observe(10f, true, ("tank", Yard));

        _known.At("tank").Should().Be(Yard);
    }

    [Test]
    public void AnOpponentOutOfTheFight_IsForgotten()
    {
        Observe(0f, true, ("tank", Gate));
        _outOfTheFight.Add("tank");

        _known.Nearest(Vector2.Zero, 150f).Should().BeNull();
        _known.At("tank").Should().BeNull();
    }

    [Test]
    public void OfSeveral_TheNearestInReachIsPicked()
    {
        Observe(0f, true, ("tank", Yard), ("truck", Gate));

        _known.Nearest(Vector2.Zero, 150f).Should().Be("truck");
        _known.Nearest(Yard, 10f).Should().Be("tank");
        _known.Nearest(Vector2.Zero, 30f).Should().BeNull();
    }

    [Test]
    public void TheWantedOne_GoesBeforeANearerOne()
    {
        Observe(0f, true, ("tank", Yard), ("truck", Gate));

        _known.Nearest(Vector2.Zero, 150f, opponent => opponent == "tank").Should().Be("tank");
        _known.Nearest(Vector2.Zero, 60f, opponent => opponent == "tank").Should().Be("truck", "the tank is out of reach");
    }

    private void Observe(float time, bool placeInSight, params (string, Vector2)[] seen) =>
        _known.Observe(time, seen.ToList(), _ => placeInSight);
}
