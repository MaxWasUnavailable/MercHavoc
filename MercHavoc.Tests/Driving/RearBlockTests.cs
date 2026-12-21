using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class RearBlockTests
{
    private const float Spacing = 9.6f;
    private const float Room = 5f;
    private const float Reach = 1.45f;
    private static readonly Vector2 North = new(0f, 1f);
    private static readonly Vector2 Leader = new(100f, 50f);
    private static readonly Vector2 Threat = Leader + North * 60f;

    [Test]
    public void Lay_SendsEachVehicleToItsPlace()
    {
        var block = new RearBlock();

        block.Lay([Vehicle(1, Leader - North * 40f, Leader - North * 20f)], Lead(moves: true), null, null, Spacing, Room);

        block.GoalOf(1).Should().Be(new RearGoal(Leader - North * 20f, false, false));
    }

    [Test]
    public void Lay_HaltsAVehicleShortOfAPlaceNearerTheThreat()
    {
        var block = new RearBlock();
        var behind = Vehicle(1, Leader - North * 30f, Leader - North * 20f);
        var ahead = Vehicle(2, Leader - North * 10f, Leader - North * 20f);

        block.Lay([behind, ahead], Lead(moves: false), Threat, null, Spacing, Room);

        block.GoalOf(1).Should().Be(new RearGoal(null, true, false));
        block.GoalOf(2).Should().Be(new RearGoal(Leader - North * 20f, false, false));
    }

    [Test]
    public void Lay_MovesAHaltedVehicleUpPastTheLeashUntilItRejoins()
    {
        var block = new RearBlock();
        var place = Leader - North * 20f;

        block.Lay([Vehicle(1, Leader - North * (RearBlock.Leash + 1f), place)], Lead(moves: true), Threat, null, Spacing, Room);
        block.GoalOf(1).Should().Be(new RearGoal(place, false, false));

        block.Lay([Vehicle(1, Leader - North * (RearBlock.Rejoin + 1f), place)], Lead(moves: true), Threat, null, Spacing, Room);
        block.GoalOf(1).Should().Be(new RearGoal(place, false, false));

        block.Lay([Vehicle(1, Leader - North * (RearBlock.Rejoin - 1f), place)], Lead(moves: true), Threat, null, Spacing, Room);
        block.GoalOf(1).Halted.Should().BeTrue();
    }

    [Test]
    public void Lay_ClearsTheFireLaneForTheBlockAsAWhole()
    {
        var block = new RearBlock();
        var lane = new FireLane(Leader, Leader - North * 80f, 3.8f, 10f);
        var vehicles = new List<RearVehicle>
        {
            Vehicle(1, Leader - North * 30f + new Vector2(0.5f, 0f), Leader - North * 20f),
            Vehicle(2, Leader - North * 31f + new Vector2(1f, 0f), Leader - North * 20f),
            Vehicle(3, Leader - North * 40f, Leader - North * 50f),
            Vehicle(4, Leader - North * 30f + new Vector2(-11.5f, 0f), Leader - North * 20f)
        };

        block.Lay(vehicles, Lead(moves: false), Threat, lane, Spacing, Room);

        var goals = new List<Vector2>();
        foreach (var vehicle in vehicles)
        {
            var goal = block.GoalOf(vehicle.Id).Point ?? vehicle.Position;
            (lane with { Width = lane.Width + Reach + GiveWay.Margin + Room - 0.01f }).Holds(goal).Should().BeFalse();
            goals.Add(goal);
        }

        for (var i = 0; i < goals.Count; i++)
        for (var j = i + 1; j < goals.Count; j++)
            Vector2.Distance(goals[i], goals[j]).Should().BeGreaterThanOrEqualTo(Spacing - 0.01f);
        block.GoalOf(1).Halted.Should().BeTrue();
    }

    [Test]
    public void Lay_StepsOffTheTrackOfTheLeaderComingAtTheBlockOrOnAlongItAndWaitsBesideIt()
    {
        var block = new RearBlock();
        var lead = Lead(moves: true);
        var clearance = lead.Room + Reach + GiveWay.Margin;

        block.Lay([Vehicle(1, Leader + North * 15f + new Vector2(2f, 0f), Leader - North * 20f),
                Vehicle(2, Leader + North * 25f + new Vector2(-clearance - 1f, 0f), Leader - North * 20f),
                Vehicle(3, Leader - North * 5f + new Vector2(2f, 0f), Leader - North * 20f),
                Vehicle(4, Leader - North * 1f + new Vector2(-2f, 0f), Leader - North * 20f)],
            lead, null, null, Spacing, Room);

        var aside = block.GoalOf(1);
        aside.Aside.Should().BeTrue();
        aside.Point!.Value.Y.Should().BeApproximately(Leader.Y + 15f, 0.01f);
        aside.Point.Value.X.Should().BeApproximately(Leader.X + clearance + Room, 0.01f);
        aside.Retreat.Should().Be(Leader + North * (15f + Spacing) + new Vector2(2f, 0f));
        block.GoalOf(2).Should().Be(new RearGoal(null, false, true));
        block.GoalOf(3).Aside.Should().BeFalse();
        var alongside = block.GoalOf(4);
        alongside.Point!.Value.X.Should().BeApproximately(Leader.X - clearance - Room, 0.01f);
        alongside.Retreat.Should().BeNull();
    }

    [Test]
    public void Lay_KeepsToThePlacesWhileTheLeaderStands()
    {
        var block = new RearBlock();

        block.Lay([Vehicle(1, Leader + North * 15f, Leader - North * 20f)], Lead(moves: false), null, null, Spacing, Room);

        block.GoalOf(1).Should().Be(new RearGoal(Leader - North * 20f, false, false));
    }

    private static RearLeader Lead(bool moves) => new(Leader, North, moves, 4f);

    private static RearVehicle Vehicle(int id, Vector2 at, Vector2 place) => new(id, at, place, Reach);
}
