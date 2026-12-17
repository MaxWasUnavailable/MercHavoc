using System.Linq;
using FluentAssertions;
using MercHavoc.Common.Profiling;

namespace MercHavoc.Tests.Profiling;

public class ProfileWindowTests
{
    private static readonly ProfileBounds Bounds = new(0.25, 1.0);

    private static ProfileWindow Window(double meanMs, params MethodTime[] methods) =>
        new("test", new FrameStatistics(100, meanMs, meanMs, meanMs, meanMs, 1, 0), methods, 0);

    private static MethodTime Mod(string method, double ms) => new(method, "MaxWasUnavailable.MercHavoc", true, false, ms, 1);

    private static MethodTime Game(string method, double ms) => new(method, "Assembly-CSharp", false, false, ms, 1);

    [Test]
    public void Of_TakesTheMeanMedianNinetyFifthPercentileAndMaximum()
    {
        var frames = Enumerable.Range(1, 20).Select(ms => (double)ms).Reverse().ToList();

        var stats = FrameStatistics.Of(frames, 40, 2);

        stats.Should().Be(new FrameStatistics(20, 10.5, 10.5, 19, 20, 2, 2));
    }

    [Test]
    public void Failures_IsEmptyForAWindowWithinTheBounds()
    {
        var window = Window(8, Mod("WeaponStrips.Update", 0.4), Mod("MissionComms.Update", 0.3), Game("ForceDirector.Update", 5));

        window.ModShare.Should().BeApproximately(0.7 / 8, 1e-9);
        window.Failures(Bounds).Should().BeEmpty();
    }

    [Test]
    public void Failures_NamesAModMethodOverTheBoundAndTheModShare()
    {
        var window = Window(48.6, Mod("ObjectiveTarget.Update", 24), Mod("WeaponStrips.Update", 8), Game("Mod-free game update", 3));

        window.Failures(Bounds).Should().Equal(
            "mod share 65.8% over 25%",
            "ObjectiveTarget.Update 24.000 ms a frame, over 1.0 ms",
            "WeaponStrips.Update 8.000 ms a frame, over 1.0 ms");
    }

    [Test]
    public void Failures_HoldsAGameMethodToNoBound()
    {
        Window(10, Game("Pathfinder.Update", 6)).Failures(Bounds).Should().BeEmpty();
    }

    [Test]
    public void Failures_NamesModMethodsThatWereNotTimed()
    {
        var window = Window(8) with { ModMethodsNotTimed = 2 };

        window.Failures(Bounds).Should().Equal("2 mod method(s) could not be timed");
    }
}
