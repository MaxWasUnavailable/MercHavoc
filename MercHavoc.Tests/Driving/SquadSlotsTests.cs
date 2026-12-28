using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class SquadSlotsTests
{
    private const float Distance = 12f;
    private const float Room = 9f;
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
    [TestCase(-90f)]
    [TestCase(180f)]
    public void Assign_OnATurnKeepsTheMembersOrderRoundTheLeader(float degrees)
    {
        var slots = new SquadSlots();
        var members = new[] { (1, Slot(North, 0)), (2, Slot(North, 1)), (3, Slot(North, 2)) };
        Assign(slots, 0f, North, members);
        var heading = Rotate(North, degrees);

        Assign(slots, 1f, heading, members);

        Round(members.Select(m => (m.Item1, m.Item2))).Should().Equal(Round(members.Select(m => (m.Item1, Slot(heading, slots.PlaceOf(m.Item1))))));
    }

    [TestCase(90f, 45f)]
    [TestCase(-90f, 45f)]
    [TestCase(180f, 60f)]
    public void Assign_OnATurnSendsNoMemberThroughTheLeadersRoom(float degrees, float half)
    {
        var slots = new SquadSlots();
        var members = new[] { (1, Slot(North, 0)), (2, Slot(North, 1)), (3, Slot(North, 2)) };
        Assign(slots, 0f, North, members);
        var heading = Rotate(North, degrees);

        Assign(slots, 1f, heading, members);

        foreach (var (id, at) in members)
            Passing(Leader, at, Slot(heading, slots.PlaceOf(id))).Should().BeGreaterThanOrEqualTo(Distance * MathF.Cos(half * MathF.PI / 180f) - 0.01f, $"member {id}");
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

    [Test]
    public void Assign_SwapsAPairOfALargeSquadWhenThatShortensTheirWays()
    {
        var slots = new SquadSlots();
        var members = Enumerable.Range(0, 8).Select(i => (i + 1, Slot(North, i))).ToArray();
        Assign(slots, 0f, North, members);
        (members[0], members[1]) = ((1, Slot(North, 1)), (2, Slot(North, 0)));

        Assign(slots, 1f, Rotate(North, 1f), members);
        Assign(slots, 2f, Rotate(North, 40f), members.Select(m => (m.Item1, m.Item2)).ToArray());

        Places(slots, 1, 2).Should().NotEqual([0, 1]);
    }

    [Test]
    public void Assign_AllocatesNothingWhileNothingChanges()
    {
        var slots = new SquadSlots();
        var members = new List<(int, Vector2)> { (1, Slot(North, 0)), (2, Slot(North, 1)), (3, Slot(North, 2)) };
        Func<int, bool, Vector2> place = (slot, _) => Slot(North, slot);
        for (var i = 0; i < 3; i++)
            slots.Assign(-i, members, North, Leader, Room, place);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 1; i < 1000; i++)
            slots.Assign(i, members, North, Leader, Room, place);

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }

    private static void Assign(SquadSlots slots, float time, Vector2 heading, params (int, Vector2)[] members) =>
        slots.Assign(time, members.ToList(), heading, Leader, Room,
            (place, files) => files ? SquadFormation.Column(Leader, heading, place, Distance, 1f) : Slot(heading, place));

    // An arc behind the leader: straight behind, then alternately 60 degrees further round either side, five to a ring.
    private static Vector2 Slot(Vector2 heading, int slot) =>
        Leader + Rotate(-heading, new[] { 0f, -60f, 60f, -120f, 120f }[slot % 5]) * Distance * (slot / 5 + 1);

    private static IEnumerable<int> Places(SquadSlots slots, params int[] ids) => (ids.Length == 0 ? [1, 2, 3] : ids).Select(slots.PlaceOf);

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        var angle = degrees * MathF.PI / 180f;
        var (sin, cos) = (MathF.Sin(angle), MathF.Cos(angle));
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    private static float Passing(Vector2 point, Vector2 from, Vector2 to)
    {
        var way = to - from;
        var along = Math.Clamp(Vector2.Dot(point - from, way) / way.LengthSquared(), 0f, 1f);
        return Vector2.Distance(point, from + way * along);
    }

    // The ids in their order round the leader, starting from the least.
    private static List<int> Round(IEnumerable<(int Id, Vector2 At)> members)
    {
        var order = members.OrderBy(m => MathF.Atan2(m.At.Y - Leader.Y, m.At.X - Leader.X)).Select(m => m.Id).ToList();
        var first = order.IndexOf(order.Min());
        return order.Skip(first).Concat(order.Take(first)).ToList();
    }
}
