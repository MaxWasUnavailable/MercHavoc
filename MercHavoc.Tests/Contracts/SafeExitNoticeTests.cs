using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class SafeExitNoticeTests
{
    private static readonly Contract WithForce = ContractFixtures.Contract() with { Force = ForceFixtures.Force() };
    private static readonly ContractObjective LastOrder = new("last", "Pick up the box", false, null) { Stage = 2, Hidden = true };

    [Test]
    public void Update_ShowsOnceWhenExitStartsToComplete()
    {
        var notice = new SafeExitNotice();

        notice.Update(false).Should().Be(SafeExitChange.None);
        notice.Update(true).Should().Be(SafeExitChange.Show);
        notice.Update(true).Should().Be(SafeExitChange.None);
    }

    [Test]
    public void Update_WithdrawsAndShowsAgainWhenTheAreaIsSafeAgain()
    {
        var notice = new SafeExitNotice();
        notice.Update(true);

        notice.Update(false).Should().Be(SafeExitChange.Withdraw);
        notice.Update(true).Should().Be(SafeExitChange.Show);
    }

    [Test]
    public void Applies_ToAContractWithAForce()
    {
        SafeExitNotice.Applies(WithForce).Should().BeTrue();
    }

    [Test]
    public void Applies_NotToAContractWithoutAForce()
    {
        SafeExitNotice.Applies(ContractFixtures.Contract()).Should().BeFalse();
    }

    [Test]
    public void Applies_NotToAContractThatEndsAtTheExtraction()
    {
        var getOut = new ContractObjective("out", "Get out", true, ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.NearExtraction))) { Stage = 2 };

        SafeExitNotice.Applies(WithForce with { Objectives = [..WithForce.Objectives, getOut] }).Should().BeFalse();
    }

    [Test]
    public void Applies_NotToAContractWithAnEscortToTheExtraction()
    {
        var toExtraction = new ContractObjective("reserves", "Walk out", true, ObjectiveSpec.Escorting(new EscortTerms("mule", 3)));
        var toSite = toExtraction with { Spec = ObjectiveSpec.Escorting(new EscortTerms("mule", 3, new ForcePlacement(ForcePlacementKind.Site))) };

        SafeExitNotice.Applies(WithForce with { Objectives = [toExtraction] }).Should().BeFalse();
        SafeExitNotice.Applies(WithForce with { Objectives = [toSite] }).Should().BeTrue();
    }

    [Test]
    public void Applies_NotToAContractWithADelivery()
    {
        var recover = new ContractObjective("crate", "Recover cargo", true,
            ObjectiveSpec.Recover(new ForcePlacement(ForcePlacementKind.Sectors), "Deliver cargo", ObjectiveSpec.DefaultDelivery));

        SafeExitNotice.Applies(WithForce with { Objectives = [recover] }).Should().BeFalse();
    }

    [Test]
    public void Text_WithNothingOpen()
    {
        SafeExitNotice.Text(WithForce.Objectives, ["Obj_Radar", "Obj_SAM"]).Should().Be("Safe to exit mission");
    }

    [Test]
    public void Text_NamesAnOpenLastOrder()
    {
        SafeExitNotice.Text([..WithForce.Objectives, LastOrder], ["Obj_Radar", "Obj_SAM"])
            .Should().Be("Safe to exit mission (bonus open: Pick up the box)");
    }

    [Test]
    public void Text_NamesNoVisibleObjective()
    {
        SafeExitNotice.Text(WithForce.Objectives, ["Obj_Radar"]).Should().Be("Safe to exit mission");
    }

    [Test]
    public void Text_LeavesOutALastOrderSettled()
    {
        SafeExitNotice.Text([..WithForce.Objectives, LastOrder], ["Obj_Radar", "Obj_SAM", "last"]).Should().Be("Safe to exit mission");
    }
}
