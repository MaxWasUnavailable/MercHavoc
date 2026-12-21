using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadPositionsTests
{
    private const float Radius = 36f;
    private const float Spacing = 12f;
    private static readonly Vector2 Threat = new(100f, 50f);
    private static readonly Vector2 West = new(-1f, 0f);
    private static readonly Func<Vector2, bool> Anywhere = _ => true;

    [Test]
    public void Lay_PutsTheMembersOnTheArcFacingItsWay()
    {
        var positions = new SquadPositions();

        positions.Lay(Arc(Threat), Members((1, Threat + West * 80f), (2, Threat + West * 80f + new Vector2(0f, 10f))), null, Anywhere);

        foreach (var id in new[] { 1, 2 })
        {
            positions.TryGet(id, out var spot).Should().BeTrue();
            Vector2.Distance(spot, Threat).Should().BeApproximately(Radius, 0.01f);
            spot.X.Should().BeLessThan(Threat.X);
        }

        Gap(positions, 1, 2).Should().BeApproximately(Spacing, 0.5f);
    }

    [Test]
    public void Lay_LeavesNoSpotInTheFireLane()
    {
        var positions = new SquadPositions();
        var player = Threat + West * 80f;
        var lane = new FireLane(player, Threat, 2f, 10f);

        positions.Lay(Arc(Threat), Members((1, player + new Vector2(0f, 6f)), (2, player), (3, player - new Vector2(0f, 6f))), lane, Anywhere);

        foreach (var id in new[] { 1, 2, 3 })
        {
            positions.TryGet(id, out var spot).Should().BeTrue();
            lane.Holds(spot).Should().BeFalse();
        }
    }

    [Test]
    public void Lay_SkipsSpotsThatCantBeUsed()
    {
        var positions = new SquadPositions();

        positions.Lay(Arc(Threat), Members((1, Threat + West * 80f)), null, spot => spot.Y > Threat.Y + 1f);

        positions.TryGet(1, out var spot).Should().BeTrue();
        spot.Y.Should().BeGreaterThan(Threat.Y + 1f);
    }

    [Test]
    public void Lay_GivesSpotsByLeastTravel()
    {
        var positions = new SquadPositions();
        var north = Threat + new Vector2(-40f, 30f);
        var south = Threat + new Vector2(-40f, -30f);

        positions.Lay(Arc(Threat), Members((1, south), (2, north)), new FireLane(Threat + West * 80f, Threat, 2f, 10f), Anywhere);

        positions.TryGet(1, out var one).Should().BeTrue();
        positions.TryGet(2, out var two).Should().BeTrue();
        one.Y.Should().BeLessThan(Threat.Y);
        two.Y.Should().BeGreaterThan(Threat.Y);
    }

    [Test]
    public void Lay_KeepsTheSpotsWhileTheAnchorMovesLessThanTheShift()
    {
        var positions = new SquadPositions();
        var members = Members((1, Threat + West * 80f));
        positions.Lay(Arc(Threat), members, null, Anywhere);
        positions.TryGet(1, out var before);

        positions.Lay(Arc(Threat + new Vector2(0f, SquadPositions.Shift - 1f)), members, null, Anywhere);
        positions.TryGet(1, out var kept);
        positions.Lay(Arc(Threat + new Vector2(0f, SquadPositions.Shift + 1f)), members, null, Anywhere);
        positions.TryGet(1, out var moved);

        kept.Should().Be(before);
        moved.Should().NotBe(before);
    }

    [Test]
    public void Lay_LaysAfreshWhenAKeptSpotFallsInTheFireLane()
    {
        var positions = new SquadPositions();
        var members = Members((1, Threat + West * 80f));
        positions.Lay(Arc(Threat), members, null, Anywhere);
        positions.TryGet(1, out var before);
        var lane = new FireLane(Threat + West * 80f, Threat, 2f, 10f);
        lane.Holds(before).Should().BeTrue();

        positions.Lay(Arc(Threat), members, lane, Anywhere);

        positions.TryGet(1, out var after).Should().BeTrue();
        lane.Holds(after).Should().BeFalse();
    }

    [Test]
    public void Lay_LeavesMembersWithoutASpotWhenTooFewCanBeUsed()
    {
        var positions = new SquadPositions();

        positions.Lay(Arc(Threat), Members((1, Threat + West * 80f), (2, Threat + West * 80f)), null, spot => spot.Y >= Threat.Y - 0.01f && spot.Y <= Threat.Y + 0.01f);

        positions.Count.Should().Be(1);
        (positions.TryGet(1, out _) ^ positions.TryGet(2, out _)).Should().BeTrue();
    }

    [Test]
    public void Lay_AllocatesNothingOnceLaid()
    {
        var positions = new SquadPositions();
        var members = Members((1, Threat + West * 80f), (2, Threat + West * 70f), (3, Threat + West * 60f));
        var lane = new FireLane(Threat + West * 80f, Threat, 2f, 10f);
        positions.Lay(Arc(Threat), members, lane, Anywhere);
        positions.Lay(Arc(Threat + new Vector2(0f, 20f)), members, lane, Anywhere);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            positions.Lay(Arc(Threat + new Vector2(0f, i % 2 == 0 ? 0f : 20f)), members, lane, Anywhere);
            positions.TryGet(2, out _);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }

    [Test]
    public void Clear_MovesAPointInTheFireLaneToItsNearerSideAndLeavesOthers()
    {
        var lane = new FireLane(Vector2.Zero, new Vector2(100f, 0f), 2f, 0f);

        lane.Clear(new Vector2(50f, -1f), 1f).Should().Be(new Vector2(50f, -3f));
        lane.Clear(new Vector2(50f, 1f), 1f).Should().Be(new Vector2(50f, 3f));
        lane.Clear(new Vector2(50f, 5f), 1f).Should().Be(new Vector2(50f, 5f));
    }

    private static SquadArc Arc(Vector2 anchor) => new(anchor, West, Radius, Spacing);

    private static List<(int Id, Vector2 Position)> Members(params (int Id, Vector2 Position)[] members) => [..members];

    private static float Gap(SquadPositions positions, int a, int b)
    {
        positions.TryGet(a, out var one);
        positions.TryGet(b, out var two);
        return Vector2.Distance(one, two);
    }
}
