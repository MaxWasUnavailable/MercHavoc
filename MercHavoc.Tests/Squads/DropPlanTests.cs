using FluentAssertions;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class DropPlanTests
{
    private static readonly DropPlan Plan = new(2f, 1.5f);

    [Test]
    public void MainUnit_IsCalledAtOnce_AndOutOnceItsPodHasFallenAndOpened()
    {
        Plan.CallAt(0).Should().Be(0f);
        Plan.OutAt(0).Should().Be(3.5f);
    }

    [Test]
    public void Lancemates_AreCalledOneStaggerApart_AfterTheMainUnit()
    {
        Plan.CallAt(1).Should().Be(DropPlan.Stagger);
        Plan.CallAt(3).Should().Be(3 * DropPlan.Stagger);
        Plan.OutAt(2).Should().Be(2 * DropPlan.Stagger + 3.5f);
    }

    [TestCase(8f, 2f, 4f)]
    [TestCase(1f, 2f, DropPlan.MinPodScale)]
    [TestCase(40f, 2f, DropPlan.MaxPodScale)]
    [TestCase(8f, 0f, 1f)]
    public void PodScale_FitsThePodToTheUnit_WithinBounds(float unitSize, float podSize, float expected) =>
        DropPlan.PodScale(unitSize, podSize).Should().BeApproximately(expected, 0.001f);
}
