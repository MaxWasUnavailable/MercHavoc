using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class GiveWayTests
{
    private const float Truck = 1.65f;
    private const float Mathilde = 3.65f;

    private static readonly Vector2 East = new(1f, 0f);

    private GiveWay _giveWay = null!;

    [SetUp]
    public void SetUp() => _giveWay = new GiveWay();

    [TestCase(1, false, 2, false, true)]
    [TestCase(2, false, 1, false, false)]
    [TestCase(1, true, 2, true, true)]
    [TestCase(4, true, 1, false, true)]
    [TestCase(1, false, 4, true, false)]
    public void GoesFirst_PutsSquadMembersBeforeOthersAndElseTheLowerNumber(int index, bool member, int other, bool otherMember, bool first) =>
        GiveWay.GoesFirst(index, member, other, otherMember).Should().Be(first);

    [Test]
    public void Step_KeepsTheMoveWithNoOneNear() =>
        Step(East, new Passer(new Vector2(20f, 0f), Vector2.Zero, Truck)).Should().Be(new GiveWayStep(East, Yield.None, true));

    [TestCase(-5f, 0f)]
    [TestCase(0f, 5f)]
    [TestCase(-4f, 0f)]
    public void Step_KeepsTheMoveForOneBesideOrBehindIt(float x, float y) =>
        Step(East, new Passer(new Vector2(x, y), Vector2.Zero, Truck)).Yield.Should().Be(Yield.None);

    [Test]
    public void Step_WaitsForOneCrossingItsWay()
    {
        var step = Step(East, new Passer(new Vector2(4f, 0f), new Vector2(0f, 8f), Truck));

        step.Should().Be(new GiveWayStep(Vector2.Zero, Yield.Wait, true));
    }

    [Test]
    public void Step_DrivesRoundOneStandingStraightAheadOnItsRightAtTheEdgeOfItsRoom()
    {
        var step = Step(East, new Passer(new Vector2(5.25f, 0f), Vector2.Zero, Truck));

        step.Yield.Should().Be(Yield.Around);
        step.Move.X.Should().BeApproximately(0f, 0.05f);
        step.Move.Y.Should().BeApproximately(-1f, 0.01f);
    }

    [Test]
    public void Step_DrivesRoundOneStandingAheadOnItsOwnSideOfIt()
    {
        var step = Step(Vector2.Normalize(new Vector2(1f, 1f)), new Passer(new Vector2(5.25f, 0f), Vector2.Zero, Truck));

        step.Yield.Should().Be(Yield.Around);
        step.Move.Y.Should().BeApproximately(1f, 0.01f);
    }

    [Test]
    public void Step_TurnsAwayFromOneStandingTheFurtherItIsWithinItsRoom()
    {
        Step(East, new Passer(new Vector2(4.3f, 0f), Vector2.Zero, Truck)).Move.X.Should().BeApproximately(-0.707f, 0.01f,
            "halfway into the margin it turns 45 degrees away from going round");
        Step(East, new Passer(new Vector2(3.3f, 0f), Vector2.Zero, Truck)).Move.Should().Be(-East, "it drives straight away at the margin");
    }

    [TestCase(1f, -1f)]
    [TestCase(-1f, 1f)]
    [TestCase(0f, 1f)]
    public void Step_MovesOffTheWayOfOneDrivingAtItToItsSideOrToItsLeft(float y, float aside)
    {
        var step = Step(Vector2.Zero, new Passer(new Vector2(-12f, y), new Vector2(12f, 0f), Truck));

        step.Yield.Should().Be(Yield.Aside);
        step.Move.X.Should().BeApproximately(0f, 0.001f);
        step.Move.Y.Should().Be(aside);
    }

    [Test]
    public void Step_TakesTheOtherSideOrDrivesOnAlongTheWayOfOneDrivingAtItWhenItsSideIsBlockedAndStaysWithNoWayOpen()
    {
        var driving = new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck);

        Step(Vector2.Zero, driving, clear: way => way.Y >= -0.5f).Move.Y.Should().Be(1f, "its own side, below the way, is blocked");
        Step(Vector2.Zero, driving, clear: way => MathF.Abs(way.Y) < 0.5f).Move.Should().Be(East);
        Step(Vector2.Zero, driving, clear: _ => false).Yield.Should().NotBe(Yield.Aside, "with no way off it, the other drives round it");
    }

    [Test]
    public void Step_DoesNotMoveOffAWayIntoTheRoomOfAnother()
    {
        var step = _giveWay.Step(0f, Vector2.Zero, Vector2.Zero, Truck, Vector2.Zero,
            [new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck), new Passer(new Vector2(0f, -4f), Vector2.Zero, Truck)], _ => true);

        step.Move.Y.Should().Be(1f, "its own side, below the way, has another within its room");
    }

    [Test]
    public void Step_StaysForOneOvertakingNoFasterThanItMovesOn() =>
        Step(Vector2.Zero, new Passer(new Vector2(-6f, 0f), new Vector2(10f, 0f), Truck), velocity: new Vector2(9.5f, 0f))
            .Yield.Should().NotBe(Yield.Aside);

    [Test]
    public void Step_DrivesRoundTheOtherSideOfOneStandingWhenItsOwnIsBlocked() =>
        Step(East, new Passer(new Vector2(5.25f, 0f), Vector2.Zero, Truck), clear: way => way.Y > -0.5f).Move.Y.Should().BeApproximately(1f, 0.01f);

    [Test]
    public void Step_BacksAwayFromOneStandingDeepWithinItsRoomWhateverItsMove()
    {
        var standing = new Passer(new Vector2(4f, 0f), Vector2.Zero, Truck);

        Step(Vector2.Zero, standing).Should().Be(new GiveWayStep(-East * 0.5f, Yield.Around, true));
        Step(new Vector2(0f, -1f), standing).Move.Should().Be(new Vector2(-0.5f, -1f));
        Step(Vector2.Zero, new Passer(new Vector2(4.9f, 0f), Vector2.Zero, Truck)).Yield.Should().Be(Yield.None, "it is within the depth of the room's edge");
    }

    [Test]
    public void Step_BacksAwayFromTheStandingPlayerOnceItIsDeeperThanTheDepthWithinItsWiderRoom()
    {
        Step(Vector2.Zero, new Passer(new Vector2(6.8f, 0f), Vector2.Zero, 1.7f, 4f)).Yield.Should().Be(Yield.Around, "the room is 7.35");
        Step(Vector2.Zero, new Passer(new Vector2(6.9f, 0f), Vector2.Zero, 1.7f, 4f)).Yield.Should().Be(Yield.None);
    }

    [Test]
    public void Step_StaysForOneDrivingAtItThatPassesClear() =>
        Step(Vector2.Zero, new Passer(new Vector2(-12f, 6f), new Vector2(12f, 0f), Truck)).Yield.Should().Be(Yield.None);

    [Test]
    public void Step_FollowsOneMovingOnAwayAheadHoweverNearAndBrakesWhenClosing()
    {
        var ahead = new Passer(new Vector2(5f, 0f), new Vector2(6f, 0f), Truck);

        Step(East, ahead, velocity: new Vector2(5f, 0f)).Yield.Should().Be(Yield.None);
        Step(East, ahead, velocity: new Vector2(7f, 0f)).Yield.Should().Be(Yield.Wait);
        Step(East, new Passer(new Vector2(4f, 0f), new Vector2(6f, 0f), Truck), velocity: new Vector2(5f, 0f)).Yield.Should().Be(Yield.None);
    }

    [Test]
    public void Step_StaysForOneDrivingAwayAsFastAsItFollows() =>
        Step(Vector2.Zero, new Passer(new Vector2(6f, 0f), new Vector2(10f, 0f), Truck), velocity: new Vector2(10f, 0f))
            .Yield.Should().Be(Yield.None);

    [Test]
    public void Step_BrakesWhenItsMotionCarriesItIntoTheRoomOfOneWithinTheLookahead()
    {
        var passer = new Passer(new Vector2(12f, 0f), Vector2.Zero, Truck);

        Step(East, passer, velocity: new Vector2(4f, 0f)).Yield.Should().Be(Yield.None);
        Step(new Vector2(0f, 1f), passer, velocity: new Vector2(10f, 0f)).Should().Be(new GiveWayStep(-East, Yield.Wait, true),
            "it drives toward the passer whatever it steers at");
    }

    [Test]
    public void Step_BrakesAtFullShortOfTheHullAndLessTheNearerTheEdgeOfTheRoomItWouldPass()
    {
        var velocity = new Vector2(10f, 0f);

        Step(East, new Passer(new Vector2(10f, 3.7f), Vector2.Zero, Truck), velocity: velocity).Should().Be(new GiveWayStep(-East, Yield.Wait, true));
        Step(East, new Passer(new Vector2(10f, 4.55f), Vector2.Zero, Truck), velocity: velocity).Move.X.Should().BeApproximately(0f, 0.01f);
        Step(East, new Passer(new Vector2(10f, 5.2f), Vector2.Zero, Truck), velocity: velocity).Yield.Should().Be(Yield.None, "it hardly brakes");
    }

    [Test]
    public void Step_BrakesForTheOneThatCallsForItMost()
    {
        Passer[] passers = [new Passer(new Vector2(10f, 5f), Vector2.Zero, Truck), new Passer(new Vector2(10f, -1f), Vector2.Zero, Truck)];

        _giveWay.Step(0f, Vector2.Zero, new Vector2(10f, 0f), Truck, East, passers, _ => true).Move.Should().Be(-East);
    }

    [Test]
    public void Step_EasesUpBehindAnotherWithoutStoppingAndStarting()
    {
        float at = 0f, speed = 12f, ahead = 14f;
        var (starts, waiting, slowest) = (0, false, speed);
        for (var time = 0f; time < 15f; time += 0.02f)
        {
            var step = _giveWay.Step(time, new Vector2(at, 0f), new Vector2(speed, 0f), Truck, East, [new Passer(new Vector2(ahead, 0f), new Vector2(5f, 0f), Truck)],
                _ => true);
            starts += step.Yield == Yield.Wait && !waiting ? 1 : 0;
            waiting = step.Yield == Yield.Wait;
            speed += (step.Move.X * 15f - speed) * 3f * 0.02f;
            at += speed * 0.02f;
            ahead += 5f * 0.02f;
            slowest = MathF.Min(slowest, speed);
        }

        starts.Should().Be(1);
        slowest.Should().BeGreaterThan(4f);
        (ahead - at).Should().BeGreaterThan(2f * Truck + GiveWay.Clearance);
    }

    [Test]
    public void Step_BrakesButDoesNotGiveWayForOneThatDoesNotGoFirst()
    {
        var crossing = new Passer(new Vector2(4.2f, 0f), new Vector2(0f, 8f), Truck, first: false);
        var driving = new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck, first: false);

        Step(East, crossing).Yield.Should().Be(Yield.None);
        Step(Vector2.Zero, driving).Yield.Should().Be(Yield.None);
        Step(East, crossing, velocity: new Vector2(6f, 0f)).Yield.Should().Be(Yield.Wait);
    }

    [Test]
    public void Step_BrakesForOneThatDoesNotGoFirstOnlyShortOfTheClearanceFromItsHull()
    {
        Step(East, new Passer(new Vector2(10f, 0f), Vector2.Zero, Truck, first: false), velocity: new Vector2(6f, 0f)).Yield.Should().Be(Yield.None);
        Step(East, new Passer(new Vector2(10f, 0f), Vector2.Zero, Truck), velocity: new Vector2(6f, 0f)).Yield.Should().Be(Yield.Wait);
    }

    [TestCase(0f)]
    [TestCase(GiveWay.Clearance)]
    public void Step_BrakesOnlyShortOfTheClearance_ForAMarginNoWiderThanIt(float margin)
    {
        var velocity = new Vector2(10f, 0f);

        Step(East, new Passer(new Vector2(10f, 3.7f), Vector2.Zero, Truck, margin), velocity: velocity).Should().Be(new GiveWayStep(-East, Yield.Wait, true));
        Step(East, new Passer(new Vector2(10f, 4.55f), Vector2.Zero, Truck, margin), velocity: velocity).Should().Be(new GiveWayStep(East, Yield.None, true));
    }

    [Test]
    public void Step_DoesNotBrakeAtACreep()
    {
        var near = new Passer(new Vector2(4.2f, 0f), Vector2.Zero, Truck, first: false);
        var across = new Vector2(0f, 1f);

        Step(across, near, velocity: new Vector2(GiveWay.Moving, 0f)).Yield.Should().Be(Yield.Wait);
        Step(across, near, velocity: new Vector2(GiveWay.Moving - 0.1f, 0f)).Should().Be(new GiveWayStep(across, Yield.None, true));
    }

    [Test]
    public void Step_DoesNotPressOnIntoOneThatDoesNotGoFirstAndDrivesRoundItOnItsRight()
    {
        var standing = new Passer(new Vector2(3.6f, 0f), Vector2.Zero, Truck, first: false);

        Step(East, standing).Should().Be(new GiveWayStep(new Vector2(0f, -1f), Yield.Around, true));
        Step(East, standing, clear: way => way.Y > -0.5f).Move.Should().Be(new Vector2(0f, 1f));
        Step(East, standing, clear: _ => false).Should().Be(new GiveWayStep(Vector2.Zero, Yield.Wait, true));
        Step(Vector2.Normalize(new Vector2(1f, 1f)), standing).Move.X.Should().BeApproximately(0f, 0.001f, "it keeps the part that passes");
        Step(East, new Passer(new Vector2(3.6f, 0f), new Vector2(0f, 3f), Truck, first: false)).Move.Should().Be(Vector2.Zero, "it waits for a moving one");
        Step(East, new Passer(new Vector2(4f, 0f), Vector2.Zero, Truck, first: false)).Yield.Should().Be(Yield.None, "its hull is clear by more than the clearance");
    }

    [Test]
    public void Step_KeepsThePassersOwnMargin()
    {
        var passer = new Passer(new Vector2(6f, 0f), new Vector2(0f, 8f), Truck, margin: 3f);

        Step(East, passer).Yield.Should().Be(Yield.Wait);
        Step(East, new Passer(passer.Position, passer.Velocity, Truck)).Yield.Should().Be(Yield.None);
    }

    [Test]
    public void Step_DoesNotBrakeForOneItPassesClear() =>
        Step(East, new Passer(new Vector2(12f, 6f), Vector2.Zero, Truck), velocity: new Vector2(10f, 0f)).Yield.Should().Be(Yield.None);

    [Test]
    public void Step_KeepsTwoMathildesHullsClear()
    {
        var step = Step(East, new Passer(new Vector2(9f, 0f), new Vector2(0f, 4f), Mathilde), reach: Mathilde);

        step.Yield.Should().Be(Yield.Wait, "two Mathilde hulls reach 7.3 between their centres");
    }

    [Test]
    public void Step_IsPatientForALimitedTimeOnEnd()
    {
        var crossing = new Passer(new Vector2(4f, 0f), new Vector2(0f, 8f), Truck);

        Step(East, crossing, time: 0f).Patient.Should().BeTrue();
        Step(East, crossing, time: GiveWay.Patience - 0.1f).Patient.Should().BeTrue();
        Step(East, crossing, time: GiveWay.Patience).Patient.Should().BeFalse();
        Step(East, new Passer(new Vector2(20f, 0f), Vector2.Zero, Truck), time: GiveWay.Patience + 1f);
        Step(East, crossing, time: GiveWay.Patience + 2f).Patient.Should().BeTrue();
    }

    [Test]
    public void Step_IsPatientForAsLongAsItMovesOffTheWayOfOneDrivingAtIt()
    {
        var driving = new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck);

        Step(Vector2.Zero, driving, time: 0f).Patient.Should().BeTrue();
        Step(Vector2.Zero, driving, time: GiveWay.Patience + 1f).Should().Be(new GiveWayStep(new Vector2(0f, -1f), Yield.Aside, true));
    }

    [Test]
    public void Holds_ASettledPasserHoldsAGoalWithinItsRoomAndTheMarginForAVehicleAsNear()
    {
        var goal = Vector2.Zero;

        GiveWay.Holds(goal, new Vector2(7f, 0f), Truck, [new Passer(goal, Vector2.Zero, Truck, settled: true)]).Should().BeTrue();
        GiveWay.Holds(goal, new Vector2(12.5f, 0f), Truck, [new Passer(new Vector2(5.5f, 0f), Vector2.Zero, Truck, settled: true)])
            .Should().BeTrue("one held short of the goal holds it in turn");
        GiveWay.Holds(goal, new Vector2(17f, 0f), Truck, [new Passer(new Vector2(3f, 0f), Vector2.Zero, Truck, settled: true), new Passer(new Vector2(10f, 0f), Vector2.Zero, Truck, held: true)])
            .Should().BeTrue("one settled by another that holds the goal holds it too");
        GiveWay.Holds(goal, new Vector2(7f, 0f), Truck, [new Passer(new Vector2(3f, 0f), Vector2.Zero, Truck, held: true)])
            .Should().BeFalse("held ones alone hold nothing once the one they stood by has left");
        GiveWay.Holds(goal, new Vector2(7f, 0f), Truck, [new Passer(goal, Vector2.Zero, Truck)]).Should().BeFalse("it stands but isn't settled");
        GiveWay.Holds(goal, new Vector2(8f, 0f), Truck, [new Passer(goal, Vector2.Zero, Truck, settled: true)]).Should().BeFalse("it is further");
        GiveWay.Holds(new Vector2(-8f, 0f), new Vector2(7f, 0f), Truck, [new Passer(goal, Vector2.Zero, Truck, settled: true)]).Should().BeFalse();
    }

    [Test]
    public void Step_LetsTwoMeetingHeadOnInAPassagePassWithoutTheirHullsMeeting()
    {
        var vehicles = new[] { new Driver(new Vector2(-30f, 0f), new Vector2(30f, 0f)), new Driver(new Vector2(30f, 0f), new Vector2(-30f, 0f)) };

        var (time, closest) = Drive(vehicles, way => MathF.Abs(way.Y) < 6f);

        time.Should().BeLessThan(20f, "both get where they are going");
        closest.Should().BeGreaterThan(2f * Truck);
    }

    [Test]
    public void Step_LetsALineOfThreeSettleShortOfAGoalTheFirstHolds()
    {
        var vehicles = new[] { new Driver(new Vector2(-30f, 0f), Vector2.Zero), new Driver(new Vector2(-38f, 0f), Vector2.Zero), new Driver(new Vector2(-46f, 0f), Vector2.Zero) };

        var (time, closest) = Drive(vehicles, _ => true);

        time.Should().BeLessThan(20f, "the two behind count the goal as reached at the room of the one before them");
        closest.Should().BeGreaterThan(2f * Truck);
    }

    [Test]
    public void Step_StopsAtTheFirstOneDrivingAtIt()
    {
        var step = _giveWay.Step(0f, Vector2.Zero, Vector2.Zero, Truck, East,
            new[] { new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck), new Passer(new Vector2(4f, 0f), new Vector2(0f, 8f), Truck) }
                .ToList(), _ => true);

        step.Yield.Should().Be(Yield.Aside);
    }

    [Test]
    public void Step_PassesOneStandingInAStreetTooNarrowForItsRoom_WhenItPresses()
    {
        var (at, closest) = AlongTheStreet(presses: true);

        at.Should().BeGreaterThan(30f);
        closest.Should().BeGreaterThan(Mathilde + Truck);
    }

    [Test]
    public void Step_StaysBehindOneStandingInAStreetTooNarrowForItsRoom_WhenItDoesNotPress() =>
        AlongTheStreet(presses: false).At.Should().BeLessThan(20f);

    [Test]
    public void Step_GivesWayToOneThatDrivesOffAgain_WhenItPresses()
    {
        for (var time = 0f; time <= GiveWay.Standoff + 0.1f; time += 0.1f)
            StepPressing(time, Vector2.Zero);

        StepPressing(3f, Vector2.Zero).Yield.Should().Be(Yield.None);
        StepPressing(3.1f, new Vector2(-8f, 0f)).Yield.Should().Be(Yield.Aside);

        GiveWayStep StepPressing(float time, Vector2 velocity) =>
            _giveWay.Step(time, Vector2.Zero, Vector2.Zero, Truck, East, [new Passer(new Vector2(6f, 0f), velocity, Truck, 4f)], _ => true, presses: true);
    }

    [Test]
    public void Step_KeepsTheRoomOfTheNextOneStanding_AfterItPassedOne()
    {
        for (var time = 0f; time <= GiveWay.Standoff + 0.1f; time += 0.1f)
            Press(time, 6f);
        _giveWay.PassesClose.Should().BeTrue();

        Press(2f, 40f);

        Press(2.1f, 6f).Yield.Should().Be(Yield.Around);

        GiveWayStep Press(float time, float ahead) =>
            _giveWay.Step(time, Vector2.Zero, Vector2.Zero, Truck, East, [new Passer(new Vector2(ahead, 0f), Vector2.Zero, Truck, 4f)], _ => true, presses: true);
    }

    // Drives a Mathilde for 20 seconds down a street 20 wide in which a truck with the player's margin stands 20 ahead.
    private (float At, float Closest) AlongTheStreet(bool presses)
    {
        const float step = 0.05f;
        var stands = new Vector2(20f, 0f);
        var (position, velocity, closest) = (Vector2.Zero, Vector2.Zero, float.MaxValue);
        for (var time = 0f; time < 20f; time += step)
        {
            var way = Vector2.Normalize(new Vector2(60f, 0f) - position);
            var move = _giveWay.Step(time, position, velocity, Mathilde, way, [new Passer(stands, Vector2.Zero, Truck, 4f)],
                to => MathF.Abs(position.Y + to.Y * (Mathilde + GiveWay.Margin)) < 10f, presses).Move;
            velocity += (move * 8f - velocity) * 3f * step;
            position += velocity * step;
            closest = Math.Min(closest, Vector2.Distance(position, stands));
        }

        return (position.X, closest);
    }

    private GiveWayStep Step(Vector2 move, Passer passer, Vector2 velocity = default, float reach = Truck, float time = 0f,
        Func<Vector2, bool>? clear = null) =>
        _giveWay.Step(time, Vector2.Zero, velocity, reach, move, [passer], clear ?? (_ => true));

    // Trucks that steer straight at their goals at up to 6 units a second, taking a third of a second to change speed, and
    // stop within 3 of them or where the goal is held, the earlier going first; the time all are settled (or 60) and the
    // least distance between two of them.
    private static (float Time, float Closest) Drive(Driver[] vehicles, Func<Vector2, bool> open)
    {
        const float speed = 6f;
        const float grip = 3f;
        const float step = 0.05f;
        var closest = float.MaxValue;
        for (var time = 0f; time < 60f; time += step)
        {
            foreach (var (vehicle, index) in vehicles.Select((v, i) => (v, i)))
            {
                var others = vehicles.Where(o => o != vehicle)
                    .Select(o => new Passer(o.Position, o.Velocity, Truck, first: Array.IndexOf(vehicles, o) < index, settled: o.Settled && !o.Held,
                        held: o.Held)).ToList();
                var to = vehicle.Goal - vehicle.Position;
                vehicle.Held = to.Length() >= 3f && GiveWay.Holds(vehicle.Goal, vehicle.Position, Truck, others);
                vehicle.Settled = to.Length() < 3f || vehicle.Held;
                var move = vehicle.Settled ? Vector2.Zero : Vector2.Normalize(to) * Math.Min(to.Length() / 6f, 1f);
                var position = vehicle.Position;
                var input = vehicle.GiveWay.Step(time, position, vehicle.Velocity, Truck, move, others,
                    way => open(position + way * (Truck + GiveWay.Margin))).Move;
                vehicle.Velocity += (input * speed - vehicle.Velocity) * Math.Min(1f, grip * step);
            }

            foreach (var vehicle in vehicles)
                vehicle.Position += vehicle.Velocity * step;
            closest = Math.Min(closest, vehicles.SelectMany(v => vehicles.Where(o => o != v).Select(o => Vector2.Distance(v.Position, o.Position))).Min());
            if (vehicles.All(v => v.Settled))
                return (time, closest);
        }

        return (60f, closest);
    }

    private sealed class Driver(Vector2 position, Vector2 goal)
    {
        public readonly GiveWay GiveWay = new();
        public readonly Vector2 Goal = goal;
        public Vector2 Position = position;
        public Vector2 Velocity;
        public bool Settled;
        public bool Held;
    }
}
