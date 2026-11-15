using FluentAssertions;
using HarmonyLib;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Tests.Requirements;

public class SelfCheckTests
{
    private static readonly SelfCheckReport Report = SelfCheck.Run([
        typeof(HealthyPatch), typeof(BrokenService), typeof(BrokenFeaturePatch), typeof(MissingTargetPatch)
    ]);

    [Test]
    public void Run_DisablesOnlyTheFeatureWithAMissingRequirement()
    {
        Report.IsEnabled(typeof(HealthyPatch)).Should().BeTrue();
        Report.IsEnabled(typeof(BrokenService)).Should().BeFalse();
        Report.IsEnabled(typeof(BrokenFeaturePatch)).Should().BeFalse("it belongs to the same feature as the broken service");
    }

    [Test]
    public void Run_ChecksPatchTargetsWithoutADeclaration()
    {
        Report.IsEnabled(typeof(MissingTargetPatch)).Should().BeFalse();
    }

    [Test]
    public void Format_ListsTheBuildCountsAndMissingMembers()
    {
        var lines = Report.Format("build-1").Split(System.Environment.NewLine);

        lines[0].Should().Be("Self-check on game build build-1: 5 requirement(s) in 3 feature(s), 2 missing");
        lines.Should().Contain(l => l.Contains("Broken: DISABLED, missing Target.Missing (not found); present: Target.Hidden, Target.Exists"));
        lines.Should().Contain(l => l.Contains("Healthy: ok (Target.Exists)"));
    }

    private static class Target
    {
        public static void Exists() { }

        private static int Hidden => 0;
    }

    [HarmonyPatch(typeof(Target), nameof(Target.Exists))]
    [Feature("Healthy")]
    private static class HealthyPatch;

    [Feature("Broken")]
    [RequiresMember(typeof(Target), "Missing")]
    [RequiresMember(typeof(Target), "Hidden")]
    private static class BrokenService;

    [HarmonyPatch(typeof(Target), nameof(Target.Exists))]
    [Feature("Broken")]
    private static class BrokenFeaturePatch;

    [HarmonyPatch(typeof(Target), "Gone")]
    private static class MissingTargetPatch;
}
