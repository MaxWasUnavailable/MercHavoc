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

    [TestCase(true, 1f)]
    [TestCase(false, -1f)]
    public void Step_DrivesRoundOneStandingStraightAheadOnTheGivenSideAtTheEdgeOfItsRoom(bool left, float y)
    {
        var step = Step(East, new Passer(new Vector2(5.25f, 0f), Vector2.Zero, Truck), left: left);

        step.Yield.Should().Be(Yield.Around);
        step.Move.X.Should().BeApproximately(0f, 0.05f);
        step.Move.Y.Should().BeApproximately(y, 0.01f);
    }

    [Test]
    public void Step_DrivesRoundOneStandingAheadOnItsOwnSideOfIt()
    {
        var step = Step(Vector2.Normalize(new Vector2(1f, -1f)), new Passer(new Vector2(5.25f, 0f), Vector2.Zero, Truck), left: true);

        step.Yield.Should().Be(Yield.Around);
        step.Move.Y.Should().BeApproximately(-1f, 0.01f);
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
    public void Step_MovesOffTheWayOfOneDrivingAtItToItsSide(float y, float aside)
    {
        var step = Step(Vector2.Zero, new Passer(new Vector2(-12f, y), new Vector2(12f, 0f), Truck));

        step.Yield.Should().Be(Yield.Aside);
        step.Move.X.Should().BeApproximately(0f, 0.001f);
        step.Move.Y.Should().Be(aside);
    }

    [Test]
    public void Step_TakesTheOtherSideOrDrivesOnAlongTheWayOfOneDrivingAtItWhenItsSideIsBlocked()
    {
        var driving = new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck);

        Step(Vector2.Zero, driving, clear: way => way.Y >= -0.5f).Move.Y.Should().Be(1f, "its own side, below the way, is blocked");
        Step(Vector2.Zero, driving, clear: way => MathF.Abs(way.Y) < 0.5f).Move.Should().Be(East);
        Step(Vector2.Zero, driving, clear: _ => false).Should().Be(new GiveWayStep(Vector2.Zero, Yield.Aside, true));
    }

    [Test]
    public void Step_DoesNotMoveOffAWayIntoTheRoomOfAnother()
    {
        var step = _giveWay.Step(0f, Vector2.Zero, Vector2.Zero, Truck, Vector2.Zero, true,
            [new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck), new Passer(new Vector2(0f, -4f), Vector2.Zero, Truck)], _ => true);

        step.Move.Y.Should().Be(1f, "its own side, below the way, has another within its room");
    }

    [Test]
    public void Step_StaysForOneOvertakingNoFasterThanItMovesOn() =>
        Step(Vector2.Zero, new Passer(new Vector2(-6f, 0f), new Vector2(10f, 0f), Truck), velocity: new Vector2(9.5f, 0f))
            .Yield.Should().NotBe(Yield.Aside);

    [Test]
    public void Step_DrivesRoundTheOtherSideOfOneStandingWhenItsOwnIsBlocked() =>
        Step(East, new Passer(new Vector2(5.25f, 0f), Vector2.Zero, Truck), left: true, clear: way => way.Y < 0.5f).Move.Y.Should().BeApproximately(-1f, 0.01f);

    [Test]
    public void Step_BacksAwayFromOneStandingDeepWithinItsRoomWhateverItsMove()
    {
        var standing = new Passer(new Vector2(4f, 0f), Vector2.Zero, Truck);

        Step(Vector2.Zero, standing).Should().Be(new GiveWayStep(-East * 0.5f, Yield.Around, true));
        Step(new Vector2(0f, -1f), standing).Move.Should().Be(new Vector2(-0.5f, -1f));
        Step(Vector2.Zero, new Passer(new Vector2(4.5f, 0f), Vector2.Zero, Truck)).Yield.Should().Be(Yield.None, "it is within half the margin of the room's edge");
    }

    [Test]
    public void Step_StaysForOneDrivingAtItThatPassesClear() =>
        Step(Vector2.Zero, new Passer(new Vector2(-12f, 6f), new Vector2(12f, 0f), Truck)).Yield.Should().Be(Yield.None);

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
    public void Step_BrakesButDoesNotGiveWayForOneThatDoesNotGoFirst()
    {
        var crossing = new Passer(new Vector2(4.6f, 0f), new Vector2(0f, 8f), Truck, first: false);
        var driving = new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck, first: false);

        Step(East, crossing).Yield.Should().Be(Yield.None);
        Step(Vector2.Zero, driving).Yield.Should().Be(Yield.None);
        Step(East, crossing, velocity: new Vector2(6f, 0f)).Yield.Should().Be(Yield.Wait);
    }

    [Test]
    public void Step_DoesNotPressOnIntoOneThatDoesNotGoFirst()
    {
        Step(East, new Passer(new Vector2(4f, 0f), Vector2.Zero, Truck, first: false)).Should().Be(new GiveWayStep(Vector2.Zero, Yield.Wait, true));
        Step(East, new Passer(new Vector2(5f, 0f), Vector2.Zero, Truck, first: false)).Yield.Should().Be(Yield.None, "it is within half the margin of the room's edge");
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
    public void Step_StopsAtTheFirstOneDrivingAtIt()
    {
        var step = _giveWay.Step(0f, Vector2.Zero, Vector2.Zero, Truck, East, true,
            new[] { new Passer(new Vector2(-12f, 1f), new Vector2(12f, 0f), Truck), new Passer(new Vector2(4f, 0f), new Vector2(0f, 8f), Truck) }
                .ToList(), _ => true);

        step.Yield.Should().Be(Yield.Aside);
    }

    private GiveWayStep Step(Vector2 move, Passer passer, Vector2 velocity = default, float reach = Truck, bool left = true, float time = 0f,
        Func<Vector2, bool>? clear = null) =>
        _giveWay.Step(time, Vector2.Zero, velocity, reach, move, left, [passer], clear ?? (_ => true));
}
