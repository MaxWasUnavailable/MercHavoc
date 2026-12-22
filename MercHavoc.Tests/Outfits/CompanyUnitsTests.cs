using System;
using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Outfits;

public class CompanyUnitsTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";
    private const string Rocket = "rocket-guid";
    private const string Plate = "plate-guid";

    private static readonly RefitRates Rates = new(2, 100);

    // Two units of the same chassis: one with a gun on mount 0, one bare. One spare gun and one rocket in stock.
    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 5000,
        [
            new UnitSpec("Creaker", Mech, 1, [new WeaponFit(0, Gun)], [new ModuleFit(0, 0, Plate)]),
            new UnitSpec("Rattler", Mech, 1, [], [])
        ],
        [new GearStock(Gun, 1), new GearStock(Rocket, 1)]);

    private static UnitLoadout Loadout(params WeaponFit[] weapons) => UnitLoadout.Empty with { Weapons = weapons };

    [Test]
    public void Found_GivesEachStarterUnitItsOwnInstanceAndStocksTheGear()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        company.Units.Should().SatisfyRespectively(
            first => first.Should().BeEquivalentTo(new { Id = 1, Name = "Creaker", Chassis = Mech }),
            second => second.Should().BeEquivalentTo(new { Id = 2, Name = "Rattler", Chassis = Mech }));
        company.Units[0].Loadout.Weapons.Should().Equal(new WeaponFit(0, Gun));
        company.Stock.Count(Gun).Should().Be(1);
        company.Stock.Count(Rocket).Should().Be(1);
    }

    [Test]
    public void Rename_ShowsTheNicknameAndAnEmptyOneRestoresTheDefaultName()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        company.Rename(1, " Old Faithful ").Name.Should().Be("Old Faithful");
        company.Unit(1).DefaultName.Should().Be("Creaker");
        company.Units[1].Name.Should().Be("Rattler");
        company.Rename(1, "").Name.Should().Be("Creaker");
        company.Unit(1).Nickname.Should().BeNull();
    }

    [Test]
    public void Rename_OfAnUnknownUnit_IsRefused() =>
        Company.Found(Scenario, BaseFixtures.Catalog).Invoking(c => c.Rename(7, "Ghost")).Should().Throw<ArgumentException>();

    [Test]
    public void Refit_TakesFittedItemsFromStockAndLeavesOtherUnitsAlone()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var refit = company.Refit(1, Loadout(new WeaponFit(0, Rocket), new WeaponFit(1, Gun)) with
        {
            Modules = [new ModuleFit(0, 0, Plate)]
        }, Rates);

        refit.Succeeded.Should().BeTrue();
        refit.Change.Fitted.Should().Equal(new GearStock(Rocket, 1));
        refit.Change.Removed.Should().BeEmpty();
        company.Stock.Count(Rocket).Should().Be(0);
        company.Stock.Count(Gun).Should().Be(1);
        company.Units[0].Loadout.Weapons.Should().Equal(new WeaponFit(0, Rocket), new WeaponFit(1, Gun));
        company.Units[1].Loadout.Should().BeEquivalentTo(UnitLoadout.Empty);
    }

    [Test]
    public void Refit_ReturnsRemovedItemsChargesScripPerItemAndSchedulesAJob()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var refit = company.Refit(1, Loadout(new WeaponFit(0, Rocket)), Rates);

        refit.Change.ItemCount.Should().Be(3);
        refit.Cost.Should().Be(300);
        refit.Job.Should().BeEquivalentTo(new { UnitId = 1, Start = CalendarDate.First, Completes = new CalendarDate(3) });
        company.Timeline.Jobs.Should().Equal(refit.Job);
        company.Timeline.JobOf(1).Should().BeSameAs(refit.Job);
        company.Date.Should().Be(CalendarDate.First);
        company.Funds.Should().Be(4700);
        company.Ledger.Entries[^1].Should().BeEquivalentTo(new
        {
            Date = CalendarDate.First, Kind = LedgerEntryKind.Refit, Amount = -300, Description = "Refit of #1 Creaker: 1 fitted, 2 removed"
        });
        company.Stock.Count(Gun).Should().Be(2);
        company.Stock.Count(Plate).Should().Be(1);
    }

    [Test]
    public void Refit_WithoutItemChanges_SchedulesNothing()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        var moved = company.Units[0].Loadout with { Weapons = [new WeaponFit(1, Gun)] };

        var refit = company.Refit(1, moved, Rates);

        refit.Succeeded.Should().BeTrue();
        refit.Job.Should().BeNull();
        company.Timeline.Jobs.Should().BeEmpty();
        company.Units[0].Loadout.Should().BeSameAs(moved);
    }

    [Test]
    public void Refit_BeyondStock_IsRefusedAndChangesNothing()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var refit = company.Refit(2, Loadout(new WeaponFit(0, Rocket), new WeaponFit(1, Rocket)), Rates);

        refit.Refusal.Should().Be(RefitRefusal.StockShortfall);
        refit.Shortfall.Should().Equal(new GearStock(Rocket, 1));
        company.Stock.Count(Rocket).Should().Be(1);
        company.Units[1].Loadout.Should().BeEquivalentTo(UnitLoadout.Empty);
        company.Timeline.Jobs.Should().BeEmpty();
    }

    [Test]
    public void Refit_OfAUnitInWork_IsRefused()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Refit(2, Loadout(new WeaponFit(0, Rocket)), Rates);

        var refit = company.Refit(2, Loadout(new WeaponFit(0, Gun)), Rates);

        refit.Refusal.Should().Be(RefitRefusal.UnitInWork);
        company.Units[1].Loadout.Weapons.Should().Equal(new WeaponFit(0, Rocket));
        company.Stock.Count(Gun).Should().Be(1);
    }

    [Test]
    public void Refit_BeyondFunds_IsRefusedAndChangesNothing()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var refit = company.Refit(2, Loadout(new WeaponFit(0, Rocket)), new RefitRates(2, 5001));

        refit.Refusal.Should().Be(RefitRefusal.InsufficientFunds);
        refit.Cost.Should().Be(5001);
        company.Funds.Should().Be(5000);
        company.Stock.Count(Rocket).Should().Be(1);
        company.Timeline.Jobs.Should().BeEmpty();
    }

    [TestCase(1, RefitRefusal.BaysBusy, 1)]
    [TestCase(2, RefitRefusal.None, 0)]
    public void Refit_IsRefusedWhileEveryBerthOfTheBaseIsTaken(int berths, RefitRefusal refusal, int rocketsLeft)
    {
        var company = Company.Found(Scenario, BaseFixtures.Of(berths: berths));
        company.Refit(1, UnitLoadout.Empty, Rates);

        var refit = company.Refit(2, Loadout(new WeaponFit(0, Rocket)), Rates);

        refit.Refusal.Should().Be(refusal);
        company.Stock.Count(Rocket).Should().Be(rocketsLeft);
    }

    [Test]
    public void Available_CountsStockPlusWhatTheUnitHadMinusWhatIsFittedNow()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        var fitting = Loadout(new WeaponFit(0, Rocket), new WeaponFit(1, Gun));

        company.Available(1, fitting, Gun).Should().Be(1);
        company.Available(1, fitting, Rocket).Should().Be(0);
        company.Available(1, fitting, Plate).Should().Be(1);
    }

    [Test]
    public void AddUnitAndStock_NumberTheNewUnitAfterTheOthersAndCountTheItems()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var unit = company.AddUnit("Spare", Mech);
        company.AddStock(Rocket, 2);

        unit.Should().BeEquivalentTo(new { Id = 3, Name = "Spare", Chassis = Mech, Condition = 1.0, Loadout = UnitLoadout.Empty });
        company.Units.Should().HaveCount(3);
        company.Stock.Count(Rocket).Should().Be(3);
    }

    [Test]
    public void AddUnit_NeverReusesAnId()
    {
        var found = Company.Found(Scenario, BaseFixtures.Catalog);
        var company = new Company(found.ScenarioId, found.Date, found.Units, 7, found.Stock, found.Ledger, found.Timeline, null, new ChassisPieceStock([]), null);

        company.AddUnit("Spare", Mech).Id.Should().Be(7);
        company.NextUnitId.Should().Be(8);
        company.Invoking(_ => new Company("broke", CalendarDate.First, found.Units, 2, found.Stock, found.Ledger, found.Timeline, null, new ChassisPieceStock([]), null))
            .Should().Throw<ArgumentException>();
    }

    [Test]
    public void StateOf_IsReadyInWorkUntilItsJobCompletesOrAWreck()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.StateOf(company.Unit(1)).Should().Be(new UnitState(UnitReadiness.Ready, null));

        var job = company.Refit(1, Loadout(new WeaponFit(0, Rocket)), Rates).Job;
        company.Wreck(2, 0.2);

        company.StateOf(company.Unit(1)).Should().Be(new UnitState(UnitReadiness.InWork, job));
        company.StateOf(company.Unit(2)).Should().Be(new UnitState(UnitReadiness.Wreck, null));
    }

    [Test]
    public void StateOf_AWreckInWork_IsInWork()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.Wreck(1, 0.2);

        var job = company.Refit(1, Loadout(new WeaponFit(0, Rocket)), Rates).Job;

        company.StateOf(company.Unit(1)).Should().Be(new UnitState(UnitReadiness.InWork, job));
    }

    [Test]
    public void DaysLeft_CountsToTheJobsCompletionOnlyForAUnitInWork()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        var job = company.Refit(1, Loadout(new WeaponFit(0, Rocket)), Rates).Job;

        var inWork = company.StateOf(company.Unit(1)).DaysLeft(company.Date);

        inWork.Should().Be(job.Completes.Day - company.Date.Day).And.BePositive();
        company.StateOf(company.Unit(1)).DaysLeft(job.Completes).Should().Be(0);
        company.StateOf(company.Unit(2)).DaysLeft(company.Date).Should().BeNull();
        new UnitState(UnitReadiness.Wreck, null).DaysLeft(company.Date).Should().BeNull();
    }

    [Test]
    public void RecordSections_ReplacesTheUnitsSectionConditions()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        company.RecordSections(2, [new SectionCondition("arm-left", 0.5, 1, [], [], [])]);
        company.RecordSections(2, [new SectionCondition("arm-left", 0, 0, [Gun], [0], [])]);

        company.Unit(2).Sections.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Section = "arm-left", Destroyed = true, Items = new[] { Gun } });
        company.Unit(1).Sections.Should().BeEmpty();
        company.Invoking(c => c.RecordSections(9, [])).Should().Throw<ArgumentException>();
    }
}
