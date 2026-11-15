using FluentAssertions;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Tests.Requirements;

public class FeaturesTests
{
    [Test]
    public void IsEnabled_FollowsThePublishedSelfCheck()
    {
        Features.Publish(typeof(FeaturesTests).Assembly, SelfCheck.Run([typeof(HealthyService), typeof(BrokenService)]));

        Features.IsEnabled(typeof(HealthyService)).Should().BeTrue();
        Features.IsEnabled(typeof(BrokenService)).Should().BeFalse();
    }

    [Test]
    public void IsEnabled_IsFalseForAnAssemblyWithoutASelfCheck()
    {
        Features.IsEnabled(typeof(FluentActions)).Should().BeFalse();
    }

    private static class Target
    {
        public static void Exists() { }
    }

    [RequiresMember(typeof(Target), nameof(Target.Exists))]
    private static class HealthyService;

    [RequiresMember(typeof(Target), "Missing")]
    private static class BrokenService;
}
