using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class AimAheadTests
{
    private const float ShotSpeed = 50f;

    private static readonly Vector2 Target = new(0f, 40f);
    private static readonly Vector2 Across = new(20f, 0f);

    private static float Flight(float distance) => distance / ShotSpeed;

    [Test]
    public void FullLead_MeetsATargetThatKeepsItsWay()
    {
        var aim = AimAhead.Of(Vector2.Zero, Target, Across, 1f, Flight);

        var seconds = Flight(aim.Length());
        Vector2.Distance(aim, Target + Across * seconds).Should().BeLessThan(0.05f);
    }

    [Test]
    public void PartialLead_FallsShortOfWhereTheTargetWillBe()
    {
        var full = AimAhead.Of(Vector2.Zero, Target, Across, 1f, Flight);
        var part = AimAhead.Of(Vector2.Zero, Target, Across, 0.4f, Flight);

        part.X.Should().BeInRange(full.X * 0.35f, full.X * 0.45f);
    }

    [Test]
    public void AShotThatIsThereAtOnce_IsAimedAtTheTargetItself() =>
        AimAhead.Of(Vector2.Zero, Target, Across, 1f, _ => 0f).Should().Be(Target);
}
