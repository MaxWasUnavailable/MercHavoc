using FluentAssertions;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class SlowedTimeTests
{
    private readonly SlowedTime _time = new();

    [Test]
    public void SlowsTheGameAndGivesItBackItsSpeed([Values(1f, 0.75f)] float speed)
    {
        var slowed = _time.Begin(speed);

        slowed.Should().BeApproximately(speed * 0.3f, 0.001f);
        _time.Holds(slowed).Should().BeTrue();
        _time.End(slowed).Should().Be(speed);
        _time.Active.Should().BeFalse();
    }

    [Test]
    public void LeavesASpeedTheGameSetMeanwhile([Values(0f, 0.5f, 1f)] float set)
    {
        _time.Begin(1f);

        _time.Holds(set).Should().BeFalse();
        _time.End(set).Should().Be(set);
    }

    [Test]
    public void BeginningTwice_SlowsOnce()
    {
        var slowed = _time.Begin(1f);

        _time.Begin(slowed).Should().Be(slowed);
        _time.End(slowed).Should().Be(1f);
    }
}
