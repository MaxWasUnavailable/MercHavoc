using FluentAssertions;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Outfits;

public class CompanyRepairTests
{
    private const string Mech = "mech-guid";

    // A destroyed section costs 1000 and 3 days, a damaged one its share of 1000 and 1 day; full armor 200; the hull 4000 and 10 days.
    private static readonly RepairRates Rates = new(1000, 200, 1, 3, 4000, 10);

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000,
        [new UnitSpec("Creaker", Mech, 1, [], []), new UnitSpec("Rattler", Mech, 1, [], [])], []);

    private static Company Damaged()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 0, [], [], []), new SectionCondition("arm-right", 0.5, 1, [], [], [])]);
        return company;
    }

    [Test]
    public void Quote_PricesEachDamagedSectionAndTheHull()
    {
        var unit = new UnitInstance(1, "Wreck", Mech, 0.25, UnitLoadout.Empty,
            [new SectionCondition("arm-left", 0, 0, [], [], []), new SectionCondition("arm-right", 0.5, 1, [], [], []), new SectionCondition("hardpoint", 1, 0.5, [], [], [])]);

        var quote = RepairQuote.For(unit, Rates);

        quote.Lines.Should().Equal(
            new RepairLine("arm-left", 1200, 3),
            new RepairLine("arm-right", 500, 1),
            new RepairLine("hardpoint", 100, 0),
            new RepairLine(RepairQuote.Hull, 3000, 8));
        quote.Cost.Should().Be(4800);
        quote.Days.Should().Be(12);
    }

    [Test]
    public void Repair_ChargesScripRestoresTheUnitAndHoldsItInWork()
    {
        var company = Damaged();

        var outcome = company.Repair(1, Rates);

        outcome.Succeeded.Should().BeTrue();
        company.Funds.Should().Be(5000 - 1700);
        company.Ledger.Entries[^1].Should().BeEquivalentTo(new { Kind = LedgerEntryKind.Repair, Description = "Repair of #1 Creaker: left arm, right arm" });
        company.Unit(1).Sections.Should().BeEmpty();
        company.Timeline.JobOf(1).Should().BeOfType<RepairJob>().Which.Completes.Should().Be(new CalendarDate(5));
    }

    [Test]
    public void Repair_ClearsAWreckSoItCanDeployOnceDone()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Wreck(2, 0.2);

        company.Repair(2, Rates).Succeeded.Should().BeTrue();

        company.Unit(2).Should().BeEquivalentTo(new { Condition = 1.0, Wrecked = false });
    }

    [Test]
    public void Repair_IsRefusedWithoutChangesWhenTheFundsDontCoverIt()
    {
        var company = Damaged();
        company.Ledger.Record(company.Date, LedgerEntryKind.Purchase, -4000, "Spent");

        var outcome = company.Repair(1, Rates);

        outcome.Refusal.Should().Be(RepairRefusal.InsufficientFunds);
        company.Unit(1).Sections.Should().HaveCount(2);
        company.Timeline.Jobs.Should().BeEmpty();
    }

    [Test]
    public void Repair_WaitsForTheItemsOnDestroyedSectionsToRoll()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 0, ["gun-guid"], [0], [])]);

        company.Repair(1, Rates).Refusal.Should().Be(RepairRefusal.ItemsAtRisk);
        Debriefing.RollItemsAtRisk(company, 1, new LossRules(0, 0, 0.1, 1, 1)).Should().BeEmpty();

        company.Repair(1, Rates).Succeeded.Should().BeTrue();
    }

    [TestCase(1, RepairRefusal.BaysBusy)]
    [TestCase(2, RepairRefusal.None)]
    public void Repair_IsRefusedWhileEveryBerthOfTheBaseIsTaken(int berths, RepairRefusal refusal)
    {
        var company = Company.Found(Scenario, BaseFixtures.Of(berths: berths));
        company.Wreck(1, 0.9);
        company.Wreck(2, 0.9);
        company.Repair(1, Rates);

        company.RepairRefusalOf(company.Unit(2), RepairQuote.For(company.Unit(2), Rates)).Should().Be(refusal);
        (company.BusyBerths, company.BerthsFull).Should().Be((1, refusal == RepairRefusal.BaysBusy));
        company.Repair(2, Rates).Refusal.Should().Be(refusal);
    }

    [TestCase(1, RepairRefusal.UnitInWork)]
    [TestCase(2, RepairRefusal.NothingToRepair)]
    public void Repair_IsRefusedForAUnitInWorkOrUndamaged(int unitId, RepairRefusal refusal)
    {
        var company = Damaged();
        company.Repair(1, Rates);

        company.Repair(unitId, Rates).Refusal.Should().Be(refusal);
    }
}
