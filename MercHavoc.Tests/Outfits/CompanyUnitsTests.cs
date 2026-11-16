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

    private static readonly UpkeepRates NoUpkeep = new(0, 0, new Dictionary<string, int>());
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
        var company = Company.Found(Scenario);

        company.Units.Should().SatisfyRespectively(
            first => first.Should().BeEquivalentTo(new { Id = 1, Name = "Creaker", Chassis = Mech }),
            second => second.Should().BeEquivalentTo(new { Id = 2, Name = "Rattler", Chassis = Mech }));
        company.Units[0].Loadout.Weapons.Should().Equal(new WeaponFit(0, Gun));
        company.SelectedUnit.Should().BeSameAs(company.Units[0]);
        company.Stock.Count(Gun).Should().Be(1);
        company.Stock.Count(Rocket).Should().Be(1);
    }

    [Test]
    public void Refit_TakesFittedItemsFromStockAndLeavesOtherUnitsAlone()
    {
        var company = Company.Found(Scenario);

        var refit = company.Refit(1, Loadout(new WeaponFit(0, Rocket), new WeaponFit(1, Gun)) with
        {
            Modules = [new ModuleFit(0, 0, Plate)]
        }, Rates, NoUpkeep);

        refit.Succeeded.Should().BeTrue();
        refit.Change.Fitted.Should().Equal(new GearStock(Rocket, 1));
        refit.Change.Removed.Should().BeEmpty();
        company.Stock.Count(Rocket).Should().Be(0);
        company.Stock.Count(Gun).Should().Be(1);
        company.Units[0].Loadout.Weapons.Should().Equal(new WeaponFit(0, Rocket), new WeaponFit(1, Gun));
        company.Units[1].Loadout.Should().BeEquivalentTo(UnitLoadout.Empty);
    }

    [Test]
    public void Refit_ReturnsRemovedItemsAndTakesDaysAndScripPerItem()
    {
        var company = Company.Found(Scenario);

        var refit = company.Refit(1, Loadout(new WeaponFit(0, Rocket)), Rates, NoUpkeep);

        refit.Change.ItemCount.Should().Be(3);
        refit.Cost.Should().Be(300);
        refit.Advance!.To.Should().Be(new CalendarDate(3));
        company.Date.Should().Be(new CalendarDate(3));
        company.Funds.Should().Be(4700);
        company.Ledger.Entries[^1].Should().BeEquivalentTo(new { Date = CalendarDate.First, Kind = LedgerEntryKind.Refit, Amount = -300 });
        company.Stock.Count(Gun).Should().Be(2);
        company.Stock.Count(Plate).Should().Be(1);
    }

    [Test]
    public void Refit_WithoutItemChanges_TakesNoTime()
    {
        var company = Company.Found(Scenario);
        var moved = company.Units[0].Loadout with { Weapons = [new WeaponFit(1, Gun)] };

        var refit = company.Refit(1, moved, Rates, NoUpkeep);

        refit.Succeeded.Should().BeTrue();
        refit.Advance.Should().BeNull();
        company.Date.Should().Be(CalendarDate.First);
        company.Units[0].Loadout.Should().BeSameAs(moved);
    }

    [Test]
    public void Refit_BeyondStock_IsRefusedAndChangesNothing()
    {
        var company = Company.Found(Scenario);

        var refit = company.Refit(2, Loadout(new WeaponFit(0, Rocket), new WeaponFit(1, Rocket)), Rates, NoUpkeep);

        refit.Succeeded.Should().BeFalse();
        refit.Shortfall.Should().Equal(new GearStock(Rocket, 1));
        company.Stock.Count(Rocket).Should().Be(1);
        company.Units[1].Loadout.Should().BeEquivalentTo(UnitLoadout.Empty);
        company.Date.Should().Be(CalendarDate.First);
    }

    [Test]
    public void Available_CountsStockPlusWhatTheUnitHadMinusWhatIsFittedNow()
    {
        var company = Company.Found(Scenario);
        var fitting = Loadout(new WeaponFit(0, Rocket), new WeaponFit(1, Gun));

        company.Available(1, fitting, Gun).Should().Be(1);
        company.Available(1, fitting, Rocket).Should().Be(0);
        company.Available(1, fitting, Plate).Should().Be(1);
    }

    [Test]
    public void AddUnitAndStock_NumberTheNewUnitAfterTheOthersAndCountTheItems()
    {
        var company = Company.Found(Scenario);

        var unit = company.AddUnit("Spare", Mech);
        company.AddStock(Rocket, 2);

        unit.Should().BeEquivalentTo(new { Id = 3, Name = "Spare", Chassis = Mech, Condition = 1.0, Loadout = UnitLoadout.Empty });
        company.Units.Should().HaveCount(3);
        company.Stock.Count(Rocket).Should().Be(3);
    }

    [Test]
    public void SelectUnit_ChangesTheSelectedUnit()
    {
        var company = Company.Found(Scenario);

        company.SelectUnit(2);

        company.SelectedUnit!.Name.Should().Be("Rattler");
        company.Invoking(c => c.SelectUnit(9)).Should().Throw<ArgumentException>();
    }
}
