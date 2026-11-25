using FluentAssertions;
using MercHavoc.Common.Driving;

namespace MercHavoc.Tests.Driving;

public class StuckWatchTests
{
    private StuckWatch _watch = null!;

    [SetUp]
    public void SetUp() => _watch = new StuckWatch(2f, 1.5f);

    [Test]
    public void Check_IsStuckOnceTheVehicleMadeTooLittleProgressForTheWindow()
    {
        _watch.Check(0f, 0f, 0f).Should().BeFalse();
        _watch.Check(1.9f, 1f, 0f).Should().BeFalse();
        _watch.Check(2f, 1f, 0f).Should().BeTrue();
        _watch.Strikes.Should().Be(1);
    }

    [Test]
    public void Check_IsNotStuckWhileTheVehicleMakesProgress()
    {
        for (var second = 0; second <= 10; second++)
            _watch.Check(second, second * 1.6f, 0f).Should().BeFalse();
        _watch.Strikes.Should().Be(0);
    }

    [Test]
    public void Check_AsksLessProgressOfASlowerVehicle()
    {
        for (var second = 0; second <= 10; second++)
            _watch.Check(second, second * 0.4f, 0f, 0.6f).Should().BeFalse();
        for (var second = 11; second <= 13; second++)
            _watch.Check(second, 4f, 0f, 0.6f);
        _watch.Strikes.Should().Be(1);
    }

    [Test]
    public void Check_AsksNoLessOfAFasterOne()
    {
        _watch.Check(0f, 0f, 0f, 6f);
        _watch.Check(2f, 1.4f, 0f, 6f).Should().BeTrue();
    }

    [Test]
    public void Check_WatchesANewWindowAfterAStrike()
    {
        _watch.Check(0f, 0f, 0f);
        _watch.Check(2f, 0f, 0f).Should().BeTrue();
        _watch.Check(3f, 0f, 0f).Should().BeFalse();
        _watch.Check(4f, 0f, 0f).Should().BeTrue();
        _watch.Strikes.Should().Be(2);
    }

    [Test]
    public void Pause_StartsANewWindowAndKeepsTheStrikes()
    {
        _watch.Check(0f, 0f, 0f);
        _watch.Check(2f, 0f, 0f);
        _watch.Pause();
        _watch.Check(10f, 0f, 0f).Should().BeFalse();
        _watch.Check(11f, 0f, 0f).Should().BeFalse();
        _watch.Strikes.Should().Be(1);
    }

    [Test]
    public void Reset_ClearsTheStrikes()
    {
        _watch.Check(0f, 0f, 0f);
        _watch.Check(2f, 0f, 0f);
        _watch.Reset();
        _watch.Strikes.Should().Be(0);
        _watch.Check(3f, 0f, 0f).Should().BeFalse();
    }
}
