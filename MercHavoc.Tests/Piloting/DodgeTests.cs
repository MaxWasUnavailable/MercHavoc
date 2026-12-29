using System;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Piloting;

namespace MercHavoc.Tests.Piloting;

public class DodgeTests
{
    private const float Hull = 1.5f;

    private static readonly Vector2 Place = Vector2.Zero;

    // A shot from ahead (up) that passes the given distance to the right of the vehicle.
    private static IncomingShot Shot(float right, float distance, float speed = 60f) => new(new Vector2(right, distance), new Vector2(0f, -speed));

    private static Vector2? Dodged(Vector2 at, Func<Vector2, bool>? open, params IncomingShot[] shots) => Dodge.From(shots, at, Place, Hull, open ?? (_ => true));

    [TestCase(0.5f, -1)]
    [TestCase(-0.5f, 1)]
    public void From_StepsAcrossTheShotsWayToTheSideItIsOn(float right, int side)
    {
        var to = Dodged(Place, null, Shot(right, 30f))!.Value;

        Math.Sign(to.X).Should().Be(side);
        to.Y.Should().BeApproximately(0f, 0.01f);
        to.Length().Should().BeLessThanOrEqualTo(Sidestep.Reach);
    }

    [TestCase(6f, 30f, 60f)]
    [TestCase(0f, -5f, 60f)]
    [TestCase(0f, 90f, 60f)]
    [TestCase(0f, 30f, 150f)]
    public void From_LeavesShotsThatPassItAreFarOffOrTooFast(float right, float distance, float speed) =>
        Dodged(Place, null, Shot(right, distance, speed)).Should().BeNull();

    [Test]
    public void From_TakesTheOtherSideWhereItsOwnIsClosedOrTooFarFromThePlace()
    {
        Dodged(Place, to => to.X >= 0f, Shot(0.5f, 30f))!.Value.X.Should().BePositive();
        Dodged(new Vector2(-2.8f, 0f), null, Shot(-2.3f, 30f))!.Value.X.Should().BeGreaterThan(-2.8f);
        Dodged(Place, _ => false, Shot(0.5f, 30f)).Should().BeNull();
    }

    [Test]
    public void From_DodgesTheShotThatIsThereFirst() =>
        Dodged(Place, null, Shot(-0.5f, 50f), Shot(0.5f, 30f))!.Value.X.Should().BeNegative();
}
