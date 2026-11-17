using System;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Squads;

public class SquadSlotsTests
{
    // Units 1 to 3 can deploy, unit 4 is in work and unit 5 a wreck (SquadTests.Outfit).
    private static SquadSlots Slots(int count) => new(SquadTests.Outfit(), count);

    [TestCase(null, 4, 4)]
    [TestCase(3, 4, 4)]
    [TestCase(1, 4, 2)]
    [TestCase(0, 4, 1)]
    [TestCase(3, 2, 2)]
    [TestCase(5, 4, 4)]
    public void Count_IsTheContractsCapWithinTheOutfitsLimit(int? contractSquadmates, int limit, int count) =>
        SquadSlots.CountFor(contractSquadmates, limit).Should().Be(count);

    [Test]
    public void Count_FollowsTheCompanysSquadLimit() =>
        SquadSlots.CountFor(null, SquadTests.Outfit().SquadLimit).Should().Be(Company.DefaultSquadLimit);

    [Test]
    public void Fill_PutsUnitsIntoTheFirstEmptySlot()
    {
        var slots = Slots(3);

        slots.Fill(2).Should().Be(SlotRefusal.None);
        slots.Fill(1).Should().Be(SlotRefusal.None);
        slots.Empty(0);
        slots.Fill(3).Should().Be(SlotRefusal.None);

        slots.Units.Should().Equal(3, 1, null);
        slots.CanDeploy.Should().BeTrue();
    }

    [TestCase(4, SlotRefusal.CantDeploy)]
    [TestCase(5, SlotRefusal.CantDeploy)]
    [TestCase(9, SlotRefusal.CantDeploy)]
    [TestCase(1, SlotRefusal.AlreadyInSquad)]
    [TestCase(3, SlotRefusal.SquadFull)]
    public void Fill_RefusesUnitsThatCantGoIntoASlot(int unitId, SlotRefusal refusal)
    {
        var slots = Slots(2);
        slots.Fill(1);
        slots.Fill(2);

        slots.Fill(unitId).Should().Be(refusal);

        slots.Units.Should().Equal(1, 2);
    }

    [Test]
    public void Place_ReplacesTheSlotsUnitOrSwapsWithTheUnitsOwnSlot()
    {
        var slots = Slots(3);
        slots.Fill(1);
        slots.Fill(2);

        slots.Place(3, 0).Should().Be(SlotRefusal.None);
        slots.Units.Should().Equal(3, 2, null);

        slots.Place(2, 0).Should().Be(SlotRefusal.None);
        slots.Units.Should().Equal(2, 3, null);

        slots.Place(4, 2).Should().Be(SlotRefusal.CantDeploy);
        slots.Place(1, 3).Should().Be(SlotRefusal.NoSuchSlot);
        slots.Units.Should().Equal(2, 3, null);
    }

    [Test]
    public void Swap_ExchangesTwoSlotsAndEmptyClearsOne()
    {
        var slots = Slots(3);
        slots.Fill(1);
        slots.Fill(2);

        slots.Swap(0, 2).Should().Be(SlotRefusal.None);
        slots.Units.Should().Equal(null, 2, 1);
        slots.CanDeploy.Should().BeFalse();

        slots.Empty(1).Should().Be(SlotRefusal.None);
        slots.Units.Should().Equal(null, null, 1);
        slots.Swap(0, 5).Should().Be(SlotRefusal.NoSuchSlot);
    }

    [Test]
    public void Prefill_TakesTheLastSquadMinusUnitsThatCantDeploy()
    {
        var slots = SquadSlots.Prefill(SquadTests.Outfit(), 3, new Squad(1, [4, 2, 9, 3]));

        slots.Units.Should().Equal(1, 2, 3);
        slots.ToSquad().Units.Should().Equal(1, 2, 3);
    }

    [Test]
    public void Prefill_LeavesTheMainSlotEmptyWhenTheMainUnitCantDeployAndKeepsToTheSlots()
    {
        var slots = SquadSlots.Prefill(SquadTests.Outfit(), 2, new Squad(5, [2, 3]));

        slots.Units.Should().Equal(null, 2);
        slots.CanDeploy.Should().BeFalse();
    }

    [Test]
    public void Refused_ListsPlacedUnitsThatCanNoLongerDeploy()
    {
        var company = SquadTests.Outfit();
        var slots = new SquadSlots(company, 2);
        slots.Fill(1);
        slots.Fill(2);
        company.Refit(2, UnitLoadout.Empty, new RefitRates(5, 0), new EngineeringBay(5));

        slots.Refused().Should().Equal((2, DeployRefusal.InWork));
    }

    [Test]
    public void Check_IsReadyWithAMainUnitThatCanDeployInSlotsMatchingTheContract()
    {
        var slots = Slots(2);
        slots.Fill(1);

        slots.Check(1, Company.DefaultSquadLimit).Should().Be(SquadCheck.Ready);
    }

    [Test]
    public void Check_RefusesSlotsThatNoLongerMatchOrLackTheMainUnit()
    {
        var slots = Slots(2);
        slots.Fill(1);
        slots.Swap(0, 1);

        slots.Check(1, Company.DefaultSquadLimit).Should().Be(SquadCheck.NoMainUnit);
        slots.Check(3, Company.DefaultSquadLimit).Should().Be(SquadCheck.SlotsChanged);
        slots.Check(null, 1).Should().Be(SquadCheck.SlotsChanged);
    }

    [Test]
    public void Check_RefusesAMainUnitThatWentIntoWorkAndChangesNothing()
    {
        var company = SquadTests.Outfit();
        var slots = new SquadSlots(company, 1);
        slots.Fill(1);
        company.Refit(1, UnitLoadout.Empty, new RefitRates(5, 0), new EngineeringBay(5));
        var funds = company.Funds;
        var entries = company.Ledger.Entries.Count;

        slots.Check(0, company.SquadLimit).Should().Be(SquadCheck.UnitCantDeploy);

        slots.Units.Should().Equal(1);
        company.Funds.Should().Be(funds);
        company.Ledger.Entries.Should().HaveCount(entries);
        company.Timeline.Jobs.Should().HaveCount(2);
    }

    [Test]
    public void Slots_NeedAtLeastOne() =>
        FluentActions.Invoking(() => Slots(0)).Should().Throw<ArgumentOutOfRangeException>();
}
