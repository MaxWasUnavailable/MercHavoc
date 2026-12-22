using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;

namespace MercHavoc.Tests.Outfits;

public class CompanyTests
{
    private const string Mech = "mech-guid";
    private const string Car = "car-guid";

    // 1000 base + 500 for the car + 1500 for the mech override = 3000 a month.
    private static readonly UpkeepRates Upkeep = new(1000, 500, new Dictionary<string, int> { [Mech] = 1500 });

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 7000,
        [Unit("Creaker", Mech), Unit("Pothole", Car)],
        [new GearStock("gun-guid", 2)]);

    private static UnitSpec Unit(string name, string chassis) => new(name, chassis, 1, [], []);

    [Test]
    public void Found_SeedsTheCompanyFromTheScenario()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        company.Should().BeEquivalentTo(new { ScenarioId = "broke", Date = CalendarDate.First, Funds = 7000, End = (OutfitEnd?)null });
        company.Units.Select(unit => unit.Name).Should().Equal("Creaker", "Pothole");
        company.Stock.Items.Should().Equal(new GearStock("gun-guid", 2));
        company.Ledger.Entries.Should().ContainSingle()
            .Which.Should().Be(new LedgerEntry(CalendarDate.First, LedgerEntryKind.Founding, 7000, "Starting funds"));
    }

    [Test]
    public void Advance_WithinAMonth_ChargesNothing()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var advance = company.Advance(29, Upkeep);

        advance.Should().BeEquivalentTo(new { To = new CalendarDate(30), WentBankrupt = false });
        advance.Charges.Should().BeEmpty();
        company.Funds.Should().Be(7000);
    }

    [Test]
    public void Advance_ChargesUpkeepOnEachMonthRollover()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var advance = company.Advance(60, Upkeep);

        advance.To.Should().Be(new CalendarDate(61));
        advance.Charges.Should().Equal(
            new LedgerEntry(new CalendarDate(31), LedgerEntryKind.Upkeep, -3000, "Upkeep for month 1: base 1,000 + 2 units 2,000"),
            new LedgerEntry(new CalendarDate(61), LedgerEntryKind.Upkeep, -3000, "Upkeep for month 2: base 1,000 + 2 units 2,000"));
        company.Funds.Should().Be(1000);
        company.HasEnded.Should().BeFalse();
    }

    [Test]
    public void Advance_WhenUpkeepCantBePaid_GoesBankruptAndStopsTheCalendar()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var advance = company.Advance(90, Upkeep);

        advance.Should().BeEquivalentTo(new { To = new CalendarDate(91), WentBankrupt = true });
        advance.Charges.Should().HaveCount(3);
        company.Funds.Should().Be(-2000);
        company.End.Should().Be(new OutfitEnd(OutfitEndReason.Bankrupt, new CalendarDate(91)));
        company.Invoking(c => c.Advance(1, Upkeep)).Should().Throw<InvalidOperationException>();
    }

    [Test]
    public void Advance_WithoutUnits_KeepsTheOutfitRunning()
    {
        var company = Company.Found(Scenario with { Units = [] }, BaseFixtures.Catalog);

        company.Advance(30, Upkeep);

        company.HasEnded.Should().BeFalse();
        company.Funds.Should().Be(6000);
    }

    [Test]
    public void NextUpkeep_IsDueAtTheNextMonthRolloverForTheCurrentRoster()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Advance(12, Upkeep);

        var forecast = company.NextUpkeep(Upkeep);

        forecast.Should().Be(new UpkeepForecast(new CalendarDate(31), 3000, "base 1,000 + 2 units 2,000", 4000));
        forecast.WouldBankrupt.Should().BeFalse();
    }

    [Test]
    public void NextUpkeep_WhenFundsDontCoverIt_WouldBankrupt()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Advance(60, Upkeep);

        var forecast = company.NextUpkeep(Upkeep);

        forecast.Should().BeEquivalentTo(new { Due = new CalendarDate(91), FundsAfter = -2000, WouldBankrupt = true });
    }

    [Test]
    public void Retire_EndsTheOutfitOnItsCurrentDate()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Advance(4, Upkeep);

        company.Retire();

        company.End.Should().Be(new OutfitEnd(OutfitEndReason.Retired, new CalendarDate(5)));
        company.Invoking(c => c.Retire()).Should().Throw<InvalidOperationException>();
    }
}
