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
    public void Check_CountsTurningInPlaceAsProgress()
    {
        var watch = TurningWatch();
        for (var second = 0; second <= 6; second++)
            watch.Check(second, 0f, 0f, heading: second * 28f).Should().BeFalse();
        watch.Strikes.Should().Be(0);
    }

    [Test]
    public void Check_CountsTurningAndMovingTogether()
    {
        var watch = TurningWatch();
        watch.Check(0f, 0f, 0f, heading: 0f);
        watch.Check(2f, 0.9f, 0f, heading: 10f).Should().BeFalse();
    }

    [Test]
    public void Check_MeasuresTheTurnTheShortWayRound()
    {
        var watch = TurningWatch();
        watch.Check(0f, 0f, 0f, heading: 175f);
        watch.Check(1f, 0f, 0f, heading: -178f).Should().BeFalse();
        watch.Check(2f, 0f, 0f, heading: -175f).Should().BeTrue();
    }

    [Test]
    public void Check_IsStuckWhileTheVehicleOnlyWobbles()
    {
        var watch = TurningWatch();
        watch.Check(0f, 0f, 0f, heading: 0f);
        watch.Check(1f, 0f, 0f, heading: 15f).Should().BeFalse();
        watch.Check(2f, 0f, 0f, heading: 5f).Should().BeTrue();
    }

    [Test]
    public void Check_IsStuckOnceTheVehicleTurnedTooLongWithoutMoving()
    {
        var watch = TurningWatch();
        var second = 0;
        while (!watch.Check(second, 0f, 0f, heading: second * 28f))
            second++;
        second.Should().Be(7);
    }

    [Test]
    public void Check_IsStuckAtTheTurnLimitWhileTheVehicleOnlyEdgesRound()
    {
        var watch = TurningWatch();
        watch.Check(0f, 0f, 0f, heading: 0f);
        watch.Check(1f, 1.3f, 0f, heading: 0f);
        var second = 2;
        while (!watch.Check(second, 1.3f, 0f, heading: second * 1.5f))
            second += 2;
        second.Should().Be(6);
    }

    [Test]
    public void Check_IsStuckOnceTheVehicleStopsTurningAndMoving()
    {
        var watch = TurningWatch();
        watch.Check(0f, 0f, 0f, heading: 0f);
        watch.Check(1f, 0f, 0f, heading: 30f).Should().BeFalse();
        watch.Check(2f, 0f, 0f, heading: 30f).Should().BeFalse();
        watch.Check(3f, 0f, 0f, heading: 30f).Should().BeTrue();
    }

    [Test]
    public void Check_DoesNotCountTurningWithoutATurnGiven()
    {
        _watch.Check(0f, 0f, 0f, heading: 0f);
        _watch.Check(2f, 0f, 0f, heading: 90f).Should().BeTrue();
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

    private static StuckWatch TurningWatch() => new(2f, 1.5f, 20f, 6f);
}
