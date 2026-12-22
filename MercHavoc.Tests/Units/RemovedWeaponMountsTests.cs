using FluentAssertions;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Saves;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Units;

public class RemovedWeaponMountsTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";

    // Unit 1 has weapon mount 1 removed and a gun on mount 0.
    private static readonly ChassisChanges Stripped = new([new WeaponMountOverride(1, EquipmentMountSpec.Removed)], [], UnitLoadout.Empty);

    private static readonly UnitLoadout Fitted = UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Gun)] };

    private static readonly StartingScenario Scenario = new("broke", "Broke", "", 50000,
        [new UnitSpec("Spike", Mech, 1, Fitted.Weapons, [], Changes: Stripped)], [new GearStock(Gun, 1)]);

    [Test]
    public void Refit_FittingARemovedMount_IsRefused()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var outcome = company.Refit(1, Fitted with { Weapons = [new WeaponFit(0, Gun), new WeaponFit(1, Gun)] }, new RefitRates(2, 100));

        outcome.Refusal.Should().Be(RefitRefusal.RemovedMount);
        company.Unit(1).Loadout.Should().Be(Fitted);
        company.Stock.Count(Gun).Should().Be(1);
    }

    [Test]
    public void Save_KeepsARemovedMount()
    {
        var company = Company.Found(Scenario, BaseFixtures.Catalog);

        var read = CompanyDocument.Read(JsonConvert.SerializeObject(CompanyDocument.From(company)), BaseFixtures.Catalog).Company!;

        read.Unit(1).Changes.RemovesWeaponMount(1).Should().BeTrue();
        read.Unit(1).Changes.RemovesWeaponMount(0).Should().BeFalse();
    }
}
