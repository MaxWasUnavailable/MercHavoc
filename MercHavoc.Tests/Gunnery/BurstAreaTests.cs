using System.Numerics;
using FluentAssertions;
using MercHavoc.Common.Gunnery;

namespace MercHavoc.Tests.Gunnery;

public class BurstAreaTests
{
    private const float ShotSpeed = 50f;
    private const float Radius = 8f;

    private static readonly BurstFuse Exact = new(15f, 75f, 0f);

    private static BurstArea ShotAt(float distance, BurstFuse? fuse = null, float spread = 0f) =>
        BurstArea.Of(Vector2.Zero, new Vector2(3f, 0f), distance, fuse ?? Exact, spread, Radius, flown => flown / ShotSpeed);

    [TestCase(47f, 0f, true)]
    [TestCase(50f, 9f, false)]
    [TestCase(41f, 0f, false)]
    [TestCase(20f, 0f, false)]
    public void ReachesWhatStandsWithinTheBurst(float x, float y, bool reached) =>
        ShotAt(50f).Reaches(new Vector2(x, y), Vector2.Zero).Should().Be(reached);

    [Test]
    public void AShotAtAnythingNearerThanTheFuseAllows_GoesOffBehindIt()
    {
        var area = ShotAt(5f);

        area.Reaches(new Vector2(5f, 0f), Vector2.Zero).Should().BeFalse();
        area.Reaches(new Vector2(20f, 0f), Vector2.Zero).Should().BeTrue();
    }

    [Test]
    public void Scatter_ReachesAlongTheWay()
    {
        var area = ShotAt(50f, Exact with { Scatter = 0.1f });

        area.Reaches(new Vector2(38f, 0f), Vector2.Zero).Should().BeTrue();
        area.Reaches(new Vector2(50f, 12f), Vector2.Zero).Should().BeFalse();
    }

    [Test]
    public void Spread_ReachesToEitherSide() =>
        ShotAt(50f, spread: 8f).Reaches(new Vector2(50f, 11f), Vector2.Zero).Should().BeTrue();

    [TestCase(-12f, true)]
    [TestCase(-3f, false)]
    [TestCase(12f, false)]
    public void ReachesWhatDrivesIntoTheBurstDuringTheFlight(float speed, bool reached) =>
        ShotAt(50f).Reaches(new Vector2(50f, 15f), new Vector2(0f, speed)).Should().Be(reached);

    [Test]
    public void ReachesWhatDrivesThroughTheBurstDuringTheFlight() =>
        ShotAt(50f, Exact with { Scatter = 0.1f }).Reaches(new Vector2(50f, 20f), new Vector2(0f, -40f)).Should().BeTrue();

    // Between the ends of a stretch longer than the burst reaches, and from one side of it to the other.
    [Test]
    public void ReachesWhatCrossesTheStretchBetweenItsEnds() =>
        ShotAt(50f, Exact with { Scatter = 0.2f }).Reaches(new Vector2(50f, 20f), new Vector2(0f, -40f)).Should().BeTrue();

    [Test]
    public void Within_CoversWhateverTheBurstCanReach()
    {
        var area = ShotAt(50f, Exact with { Scatter = 0.1f });

        Vector2.Distance(area.Middle, new Vector2(63f + 10f, 0f)).Should().BeLessThanOrEqualTo(area.Within(10f));
        area.Nearest(new Vector2(50f, 30f)).Should().Be(new Vector2(50f, 0f));
    }
}
