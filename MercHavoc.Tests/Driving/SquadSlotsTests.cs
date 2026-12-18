using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadSlotsTests
{
    private const float Distance = 12f;
    private static readonly Vector2 Leader = new(100f, 50f);
    private static readonly Vector2 North = new(0f, 1f);
    private static readonly Vector2 South = new(0f, -1f);
    private static readonly Vector2 East = new(1f, 0f);

    [Test]
    public void Assign_GivesEachMemberTheSlotNearestIt()
    {
        var slots = new SquadSlots();

        Assign(slots, 0f, North, (1, Slot(North, 2)), (2, Slot(North, 0)), (3, Slot(North, 1)));

        Places(slots).Should().Equal(2, 0, 1);
    }

    [Test]
    public void Assign_KeepsThePlacesWhileTheLeaderTurnsLessThanTheTurn()
    {
        var slots = new SquadSlots();
        Assign(slots, 0f, North, (1, Slot(North, 0)), (2, Slot(North, 1)), (3, Slot(North, 2)));
        var turned = Rotate(North, 25f);

        Assign(slots, 1f, turned, (1, Slot(North, 2)), (2, Slot(North, 1)), (3, Slot(North, 0)));

        Places(slots).Should().Equal(0, 1, 2);
    }

    [TestCase(90f)]
    [TestCase(180f)]
    public void Assign_OnATurnSendsTheMembersOnWaysThatDontCross(float degrees)
    {
        var slots = new SquadSlots();
        var members = new[] { (1, Slot(North, 0)), (2, Slot(North, 1)), (3, Slot(North, 2)) };
        Assign(slots, 0f, North, members);
        var heading = Rotate(North, degrees);

        Assign(slots, 1f, heading, members);

        var ways = members.Select(m => (From: m.Item2, To: Slot(heading, slots.PlaceOf(m.Item1)))).ToList();
        for (var i = 0; i < ways.Count; i++)
        for (var j = i + 1; j < ways.Count; j++)
            Crosses(ways[i].From, ways[i].To, ways[j].From, ways[j].To).Should().BeFalse($"ways {i} and {j} cross");
    }

    [Test]
    public void Assign_OnAHalfTurnKeepsTheMembersOnEitherSideOnTheirSide()
    {
        var slots = new SquadSlots();
        var members = new[] { (1, Slot(North, 0)), (2, Slot(North, 1)), (3, Slot(North, 2)) };
        Assign(slots, 0f, North, members);

        Assign(slots, 1f, South, members);

        foreach (var (id, at) in members.Skip(1))
            Slot(South, slots.PlaceOf(id)).X.Should().BeApproximately(at.X, 0.01f);
    }

    [Test]
    public void Assign_KeepsThePlacesWhenASwapSavesLessThanTheGain()
    {
        var slots = new SquadSlots();
        Assign(slots, 0f, North, (1, Slot(North, 0)), (2, Slot(North, 1)));
        var middle = (Slot(North, 0) + Slot(North, 1)) / 2f;

        Assign(slots, 1f, East, (1, middle + new Vector2(0.2f, 0f)), (2, middle - new Vector2(0.2f, 0f)));

        Places(slots, 1, 2).Should().Equal(0, 1);
    }

    [Test]
    public void Assign_GivesTheMembersLeftThePlacesFromTheFirst()
    {
        var slots = new SquadSlots();
        Assign(slots, 0f, North, (1, Slot(North, 0)), (2, Slot(North, 1)), (3, Slot(North, 2)));

        Assign(slots, 1f, North, (2, Slot(North, 1)), (3, Slot(North, 2)), (4, Slot(North, 0)));

        slots.PlaceOf(1).Should().Be(-1);
        Places(slots, 2, 3, 4).Should().BeEquivalentTo([0, 1, 2]);
        slots.PlaceOf(4).Should().Be(0);
    }

    [Test]
    public void Files_ForTheFileTimeAfterASlotWasOutOfReach()
    {
        var slots = new SquadSlots();
        Assign(slots, 0f, North, (1, Slot(North, 0)));
        slots.Files.Should().BeFalse();

        slots.Narrow(1f);
        Assign(slots, 1f, North, (1, Slot(North, 0)));
        slots.Files.Should().BeTrue();

        Assign(slots, 1f + SquadSlots.FileTime, North, (1, Slot(North, 0)));
        slots.Files.Should().BeFalse();
    }

    [Test]
    public void Assign_PutsTheMemberNearestTheLeaderFirstInTheFile()
    {
        var slots = new SquadSlots();
        var members = new[] { (1, Slot(North, 1)), (2, Slot(North, 2)), (3, Leader + new Vector2(1f, -30f)) };
        Assign(slots, 0f, North, members);

        slots.Narrow(1f);
        Assign(slots, 1f, North, members);

        slots.PlaceOf(3).Should().Be(2);
        Places(slots, 1, 2).Should().BeEquivalentTo([0, 1]);
    }

    private static void Assign(SquadSlots slots, float time, Vector2 heading, params (int, Vector2)[] members) =>
        slots.Assign(time, members.ToList(), heading,
            (place, files) => files ? SquadFormation.Column(Leader, heading, place, Distance) : Slot(heading, place));

    private static Vector2 Slot(Vector2 heading, int slot) => SquadFormation.Slot(Leader, heading, slot, Distance);

    private static IEnumerable<int> Places(SquadSlots slots, params int[] ids) => (ids.Length == 0 ? [1, 2, 3] : ids).Select(slots.PlaceOf);

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        var angle = degrees * System.MathF.PI / 180f;
        var (sin, cos) = (System.MathF.Sin(angle), System.MathF.Cos(angle));
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        static float Side(Vector2 o, Vector2 p, Vector2 q) => (p.X - o.X) * (q.Y - o.Y) - (p.Y - o.Y) * (q.X - o.X);
        return Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
    }
}
