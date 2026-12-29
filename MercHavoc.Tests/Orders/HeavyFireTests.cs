using FluentAssertions;
using MercHavoc.Common.Orders;

namespace MercHavoc.Tests.Orders;

public class HeavyFireTests
{
    [Test]
    public void ALargeLossWithinTheWindow_IsHeavyFire_UntilTheCalm()
    {
        var fire = new HeavyFire();
        fire.Observe(0f, 1f).Should().BeFalse();
        fire.Observe(1f, 0.93f).Should().BeFalse();

        fire.Observe(2f, 0.8f).Should().BeTrue();

        fire.Observe(2f + HeavyFire.Calm - 0.1f, 0.8f).Should().BeTrue();
        fire.Observe(2f + HeavyFire.Window + HeavyFire.Calm + 0.1f, 0.8f).Should().BeFalse();
    }

    [Test]
    public void ASlowLoss_IsNot()
    {
        var fire = new HeavyFire();
        var condition = 1f;
        for (var time = 0f; time < 20f; time += 0.25f, condition -= 0.0075f)
            fire.Observe(time, condition).Should().BeFalse();
    }

    [Test]
    public void Reset_ForgetsTheLosses()
    {
        var fire = new HeavyFire();
        fire.Observe(0f, 1f);
        fire.Observe(1f, 0.5f).Should().BeTrue();

        fire.Reset();

        fire.Observe(1.25f, 0.5f).Should().BeFalse();
    }
}
