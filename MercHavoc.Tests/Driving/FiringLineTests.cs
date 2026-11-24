using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class FiringLineTests
{
    private static readonly Vector2 Target = new(100f, 0f);

    [Test]
    public void Aside_IsNullWithoutAnotherWithinTheSpacing() =>
        FiringLine.Aside(Vector2.Zero, Target, [new Vector2(0f, 6f), new Vector2(-7f, 0f)], 6f, true).Should().BeNull();

    [TestCase(2f)]
    [TestCase(-2f)]
    public void Aside_MovesAwayFromTheOthersAtTheSameDistanceFromTheTarget(float otherY)
    {
        var aside = FiringLine.Aside(Vector2.Zero, Target, [new Vector2(0f, otherY)], 6f, true)!.Value;

        (aside.Y * otherY).Should().BeNegative();
        Vector2.Distance(aside, Target).Should().BeApproximately(100f, 0.01f);
        aside.Length().Should().BeApproximately(6f, 0.01f);
    }

    [Test]
    public void Aside_TakesTheGivenSideWhenTheOthersAreOnNone()
    {
        var left = FiringLine.Aside(Vector2.Zero, Target, [Vector2.Zero], 6f, true)!.Value;
        var right = FiringLine.Aside(Vector2.Zero, Target, [Vector2.Zero], 6f, false)!.Value;

        left.Y.Should().BePositive();
        right.Y.Should().BeNegative();
    }

    [Test]
    public void Aside_IsNullOnTopOfTheTarget() =>
        FiringLine.Aside(Target, Target, [Target], 6f, true).Should().BeNull();
}
