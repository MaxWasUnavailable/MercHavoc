using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Orders;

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
    public void Lay_MovesASpotAlongTheArcToABetterOneNearIt_AndKeepsItsMembersApart()
    {
        var positions = new SquadPositions();
        var members = Members((1, Threat + West * 80f), (2, Threat + West * 80f + Vector2.UnitY * 40f));

        positions.Lay(Arc(Threat), members, null, Anywhere, spot => spot.Y > Threat.Y + 1f);

        positions.TryGet(1, out var moved).Should().BeTrue();
        moved.Y.Should().BeInRange(Threat.Y + 1f, Threat.Y + 3f);
        Vector2.Distance(moved, Threat).Should().BeApproximately(Radius, 0.01f);
        Gap(positions, 1, 2).Should().BeGreaterThanOrEqualTo(Spacing - 0.1f);
    }

    [Test]
    public void Lay_LeavesOutASpotThatCantBeUsed_RatherThanMoveIt()
    {
        var (plain, moving) = (new SquadPositions(), new SquadPositions());
        var members = Members((1, Threat + West * 80f));

        plain.Lay(Arc(Threat), members, null, OffTheMiddle);
        moving.Lay(Arc(Threat), members, null, OffTheMiddle, Anywhere);

        plain.TryGet(1, out var spot).Should().BeTrue();
        moving.TryGet(1, out var same).Should().BeTrue();
        same.Should().Be(spot);

        static bool OffTheMiddle(Vector2 point) => MathF.Abs(point.Y - Threat.Y) > 1f;
    }

    [Test]
    public void Lay_LeavesASpotWithoutABetterOneNearItWhereItIs()
    {
        var positions = new SquadPositions();

        positions.Lay(Arc(Threat), Members((1, Threat + West * 80f)), null, Anywhere, spot => spot.Y > Threat.Y + 20f);

        positions.TryGet(1, out var spot).Should().BeTrue();
        spot.Y.Should().BeApproximately(Threat.Y, 0.01f);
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

    [TestCase(PositionShape.Line, "0,12 0,0 0,-12")]
    [TestCase(PositionShape.Column, "0,0 -12,0 -24,0")]
    [TestCase(PositionShape.Wedge, "-8.5,8.5 0,0 -8.5,-8.5")]
    [TestCase(PositionShape.Arc, "6,10.4 12,0 6,-10.4")]
    public void Lay_PutsThreeInTheShapeOfAPostFacingItsWay(PositionShape shape, string places)
    {
        Places(shape, Vector2.UnitX, 3).Should().Equal(places.Split(' '));
    }

    [TestCase(PositionShape.Line, "0,6 0,-6")]
    [TestCase(PositionShape.Column, "0,0 -12,0")]
    [TestCase(PositionShape.Wedge, "-8.5,8.5 0,0")]
    [TestCase(PositionShape.Arc, "10.4,6 10.4,-6")]
    public void Lay_PutsTwoInTheShapeOfAPost(PositionShape shape, string places)
    {
        Places(shape, Vector2.UnitX, 2).Should().Equal(places.Split(' '));
    }

    [Test]
    public void Lay_PutsOneAloneAtThePoint([Values] PositionShape shape) => Places(shape, Vector2.UnitY, 1).Should().Equal("0,0");

    [Test]
    public void Lay_KeepsTheMembersOfAPostApart([Values] PositionShape shape)
    {
        var positions = Laid(shape, Vector2.UnitY, SquadPositions.MaxMembers, Anywhere);

        Closest(positions, SquadPositions.MaxMembers).Should().BeGreaterThanOrEqualTo(Spacing - 0.01f);
    }

    [Test]
    public void Lay_MovesAPlaceThatCannotBeStoodOnToTheNearestThatCan()
    {
        var positions = Laid(PositionShape.Line, Vector2.UnitX, 3, at => at.Y < 10f);

        positions.TryGet(1, out var moved);
        moved.Y.Should().BeInRange(6f, 10f);
        Vector2.Distance(moved, new Vector2(0f, 12f)).Should().BeLessThan(10f);
        positions.TryGet(2, out var middle);
        middle.Should().Be(Vector2.Zero);
        Closest(positions, 3).Should().BeGreaterThanOrEqualTo(Spacing - 0.02f);
    }

    [Test]
    public void Lay_StandsTheMembersApartInAStreetTooNarrowForTheShape([Values] PositionShape shape)
    {
        static bool Street(Vector2 at) => MathF.Abs(at.Y) < 4f;

        var positions = Laid(shape, Vector2.UnitX, 3, Street);

        for (var id = 1; id <= 3; id++)
        {
            positions.TryGet(id, out var place).Should().BeTrue();
            Street(place).Should().BeTrue();
        }

        Closest(positions, 3).Should().BeGreaterThanOrEqualTo(Spacing - 0.02f);
    }

    [Test]
    public void Lay_GivesEveryMemberOfAPostAPlace_WhenNoneCanBeStoodOn()
    {
        Laid(PositionShape.Line, Vector2.UnitX, 3, _ => false).Count.Should().Be(3);
    }

    [Test]
    public void Lay_ClosesUpAPostWhenAMemberLeaves_AndKeepsItOtherwise()
    {
        var post = new SquadPost(Vector2.Zero, Vector2.UnitX, PositionShape.Line, Spacing);
        var positions = Laid(PositionShape.Line, Vector2.UnitX, 3, Anywhere);

        positions.Lay(post, Members((1, new Vector2(0f, -50f)), (2, Vector2.Zero), (3, new Vector2(0f, 50f))), Anywhere);
        positions.TryGet(1, out var kept);
        positions.Lay(post, Members((1, new Vector2(0f, 12f)), (3, new Vector2(0f, -12f))), Anywhere);

        kept.Should().Be(new Vector2(0f, 12f), "members that move about keep their places");
        positions.TryGet(1, out var one);
        positions.TryGet(3, out var three);
        one.Should().Be(new Vector2(0f, 6f));
        three.Should().Be(new Vector2(0f, -6f));
        positions.TryGet(2, out _).Should().BeFalse();
    }

    [Test]
    public void Lay_KeepsTheMembersOfAColumnInTheOrderTheyAreIn()
    {
        var positions = new SquadPositions();

        positions.Lay(new SquadPost(new Vector2(50f, 0f), Vector2.UnitX, PositionShape.Column, Spacing),
            Members((1, new Vector2(10f, 0f)), (2, new Vector2(-10f, 20f)), (3, Vector2.Zero)), Anywhere);

        positions.TryGet(1, out var head);
        positions.TryGet(3, out var middle);
        positions.TryGet(2, out var tail);
        (head.X, middle.X, tail.X).Should().Be((50f, 38f, 26f));
    }

    // The places of a post at the origin, its members coming from their own sides in a row, from left to right.
    private static IEnumerable<string> Places(PositionShape shape, Vector2 facing, int count)
    {
        var positions = Laid(shape, facing, count, Anywhere);
        for (var id = 1; id <= count; id++)
        {
            positions.TryGet(id, out var at).Should().BeTrue();
            yield return FormattableString.Invariant($"{MathF.Round(at.X, 1) + 0f:0.#},{MathF.Round(at.Y, 1) + 0f:0.#}");
        }
    }

    private static SquadPositions Laid(PositionShape shape, Vector2 facing, int count, Func<Vector2, bool> usable)
    {
        var positions = new SquadPositions();
        var members = new List<(int Id, Vector2 Position)>();
        for (var i = 0; i < count; i++)
            members.Add((i + 1, shape == PositionShape.Column ? new Vector2(-12f * i, 0f) : new Vector2(0f, 12f * ((count - 1) / 2f - i))));
        positions.Lay(new SquadPost(Vector2.Zero, facing, shape, Spacing), members, usable);
        return positions;
    }

    private static float Closest(SquadPositions positions, int count)
    {
        var closest = float.MaxValue;
        for (var a = 1; a <= count; a++)
            for (var b = a + 1; b <= count; b++)
                closest = MathF.Min(closest, Gap(positions, a, b));
        return closest;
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
