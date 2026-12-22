using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Economy;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Units;

public class LockedItemsTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";
    private const string Railgun = "railgun-guid";
    private const string Plate = "plate-guid";

    // Unit 1 has a railgun locked on mount 0 (retyped to take it) and a gun on mount 1; unit 2 is a stock chassis.
    private static readonly ChassisChanges Prototype = new(
        [new WeaponMountOverride(0, new EquipmentMountSpec(["Medium"], ["Experimental"]))],
        [new ModuleMountOverride(0, new ModuleMountSpec(3, ["Armor"], "Armor"))],
        UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Railgun)] });

    private static readonly UnitLoadout Fitted = UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Railgun), new WeaponFit(1, Gun)] };

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 50000,
        [new UnitSpec("Spike", Mech, 1, Fitted.Weapons, [], Changes: Prototype), new UnitSpec("Creaker", Mech, 1, [], [])],
        [new GearStock(Gun, 1), new GearStock(Railgun, 1)]);

    private static readonly RefitRates RefitRates = new(2, 100);
    private static readonly RepairRates RepairRates = new(1000, 200, 1, 3, 4000, 10, 0.5);

    private static readonly PriceBasis[] Items =
    [
        new(Mech, "Badger", ContentKind.Vehicle, [[new ResourceAmount("Salvage", 1000)]]),
        new(Gun, "MG7", ContentKind.Equipment, [[new ResourceAmount("Salvage", 100)]]),
        new(Railgun, "Railgun", ContentKind.Equipment, [[new ResourceAmount("Salvage", 1000)]])
    ];

    // Everything at 10 Scrip per salvage; the market pays half.
    private static readonly PricingRules Pricing = new(new Dictionary<string, int> { ["Salvage"] = 10 },
        new Dictionary<ContentKind, double> { [ContentKind.Vehicle] = 1, [ContentKind.Equipment] = 1 }, 50, 0.5, new Dictionary<string, int>());

    private static readonly Market Market = new(Items, Pricing);


    [Test]
    public void BuyVariant_GivesTheUnitTheVariantsChassisChanges()
    {
        var variant = new Variant("mech-x", "Badger X", null, Mech, Fitted, [VariantAvailability.Market]) { Changes = Prototype };

        var unit = new Market(Items, Pricing, [variant], stock: StockFixtures.Rules(basics: ["variant:mech-x"])).BuyVariant(Company.Found(Scenario, BaseFixtures.Catalog), "mech-x");

        unit.Changes.Should().Be(Prototype);
    }

    [Test]
    public void Changes_ReplaceTheChangedMounts()
    {
        var stock = new ChassisMounts(
            [new EquipmentMountSpec(["Light"], ["Ballistic"]), new EquipmentMountSpec(["Light"], ["Ballistic"])],
            [new ModuleMountSpec(2, ["Armor", "System"], "Body")]);

        var mounts = Prototype.Apply(stock);

        mounts.Weapons.Should().Equal(Prototype.WeaponMounts[0].Spec, stock.Weapons[1]);
        mounts.Modules.Should().Equal(Prototype.ModuleMounts[0].Spec);
    }

    [Test]
    public void Refit_KeepingTheLockedItems_IsCarriedOut()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var outcome = company.Refit(1, Fitted with { Weapons = [new WeaponFit(0, Railgun)] }, RefitRates);

        outcome.Succeeded.Should().BeTrue();
        company.Stock.Count(Gun).Should().Be(2);
    }

    [Test]
    public void Refit_RemovingReplacingOrMovingALockedItem_IsRefused()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        UnitLoadout[] refits =
        [
            Fitted with { Weapons = [new WeaponFit(1, Gun)] },
            Fitted with { Weapons = [new WeaponFit(0, Gun), new WeaponFit(1, Gun)] },
            Fitted with { Weapons = [new WeaponFit(0, Gun), new WeaponFit(1, Railgun)] }
        ];

        foreach (var refit in refits)
            company.Refit(1, refit, RefitRates).Refusal.Should().Be(RefitRefusal.LockedItems);
        company.Unit(1).Loadout.Should().Be(Fitted);
        company.Stock.Count(Railgun).Should().Be(1);
    }

    [Test]
    public void SellUnit_SellsTheLockedItemsWithTheUnit()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var entry = Market.SellUnit(company, 1);

        // 5000 for the chassis and 5000 for the railgun; the gun goes back to stock.
        entry.Amount.Should().Be(10000);
        entry.Description.Should().Be("Sold unit #1 Spike (Badger, 100% condition, with 1 locked item); 1 fitted item returned to stock");
        company.Stock.Count(Gun).Should().Be(2);
        company.Stock.Count(Railgun).Should().Be(1);
    }

    [Test]
    public void LockedItemsOnADestroyedSection_NeverRiskLossAndCostTheirShareToRestore()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 1, [Railgun, Gun], [0, 1], [])]);
        var losses = new LossRules(0, 0, 0.1, 0, 0);

        var lost = Debriefing.RollItemsAtRisk(company, 1, losses);

        lost.Should().Equal(Gun);
        company.Unit(1).Loadout.Weapons.Should().Equal(new WeaponFit(0, Railgun));
        company.Unit(1).Sections.Single().LockedItems.Should().Equal(Railgun);
        // The chassis only: the railgun is out until the section is repaired.
        Market.SellPrice(company.Unit(1)).Should().Be(5000);

        // The section's 1000 and half the railgun's 10000.
        var outcome = company.Repair(1, RepairRates, item => Market.Find(item)?.Price ?? 0);
        outcome.Quote.Lines.Should().Equal(new RepairLine("arm-left", 6000, 3));
        company.Unit(1).Sections.Should().BeEmpty();
        Market.SellPrice(company.Unit(1)).Should().Be(10000);
    }

    [Test]
    public void RecordingSectionsAgain_KeepsTheLockedItemsOfAnUnrepairedDestroyedSection()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 1, [], [], [Railgun])]);

        // The next mission: a hit on the other arm records every damaged section again, as it is now.
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 1, [], [], []), new SectionCondition("arm-right", 0.5, 1, [], [], [])]);

        company.Unit(1).Sections.Select(s => s.LockedItems).Should().BeEquivalentTo(new[] { new[] { Railgun }, Array.Empty<string>() },
            options => options.WithStrictOrdering());
        Market.SellPrice(company.Unit(1)).Should().Be(5000);
    }

    [Test]
    public void ATotaledUnit_KeepsItsLockedItemsWhenRecoveredAndTakesThemWhenLost()
    {
        var record = new ContractRecord("c1", "Raid", "militia", "Militia", ContractEnding.UnitLost, 0, 1, 2, CalendarDate.First, 0);
        var outcome = new MissionOutcome(1, true, [], [], 50, null);
        DebriefRules Rules(double recovery) => new(new LossRules(recovery, recovery, 0.1, 0, 0),
            new SalvageRules(3, new Dictionary<string, int>(), 0.3, [], 1), new LootTables(new Dictionary<string, IReadOnlyList<LootEntry>>()));

        var recovered = Company.Found(Scenario, BaseFixtures.Catalog);
        Debriefing.Resolve(recovered, record, outcome, Rules(1));
        recovered.Unit(1).Loadout.Weapons.Should().Equal(new WeaponFit(0, Railgun));

        var lost = Company.Found(Scenario, BaseFixtures.Catalog);
        Debriefing.Resolve(lost, record, outcome, Rules(0)).Units[0].ItemsLost.Should().Equal(Gun);
        lost.Stock.Count(Railgun).Should().Be(1);
    }

    [Test]
    public void Save_KeepsTheChassisChangesAndTheLockedItemsOfDestroyedSections()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);
        company.RecordSections(1, [new SectionCondition("arm-left", 0, 1, [], [], [Railgun])]);

        var read = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;

        read.Unit(1).Changes.Should().BeEquivalentTo(Prototype);
        read.Unit(1).Sections.Single().LockedItems.Should().Equal(Railgun);
        read.Unit(2).Changes.IsNone.Should().BeTrue();
    }
}
