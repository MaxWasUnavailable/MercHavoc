using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Units;

public class RefitPlanTests
{
    private const string Mech = "mech-guid";
    private const string Gun = "gun-guid";
    private const string Rocket = "rocket-guid";
    private const string Plate = "plate-guid";

    private static readonly RefitRates Rates = new(2, 100);

    // A gun on weapon mount 0, a rocket on mount 2, a plate in module mount 0 slot 0.
    private static readonly UnitLoadout Fitted = new(
        [new WeaponFit(0, Gun), new WeaponFit(2, Rocket)],
        [new ModuleFit(0, 0, Plate)],
        [new WeaponGroup(false, [0, 2])]);

    // Weapon mount 1 removed.
    private static readonly ChassisChanges Stripped = new([new WeaponMountOverride(1, EquipmentMountSpec.Removed)], [], UnitLoadout.Empty);

    private static UnitInstance Unit(ChassisChanges? changes = null) => new(1, "Creaker", Mech, 1, Fitted, changes: changes);

    [Test]
    public void For_ListsWhatEachMountFitsAndRemovesAndPricesTheItems()
    {
        var plan = RefitPlan.For(Unit(), Fitted with
        {
            Weapons = [new WeaponFit(0, Rocket), new WeaponFit(2, Rocket)],
            Modules = [new ModuleFit(0, 0, Plate), new ModuleFit(1, 0, Plate)]
        }, Rates);

        plan.Mounts.Should().BeEquivalentTo(new[]
        {
            new MountChange(MountKind.Weapon, 0, 1, [new GearStock(Rocket, 1)], [new GearStock(Gun, 1)]),
            new MountChange(MountKind.Module, 1, 2, [new GearStock(Plate, 1)], [])
        }, options => options.WithStrictOrdering());
        plan.Cost.Should().Be(300);
        plan.Days.Should().Be(2);
        plan.IsEmpty.Should().BeFalse();
    }

    [Test]
    public void For_AMoveBetweenMounts_ShowsOnBothAndIsFree()
    {
        var plan = RefitPlan.For(Unit(), Fitted with { Weapons = [new WeaponFit(1, Gun), new WeaponFit(2, Rocket)] }, Rates);

        plan.Mounts.Select(m => (m.Mount, m.Fitted.Count, m.Removed.Count)).Should().Equal((0, 0, 1), (1, 1, 0));
        plan.Cost.Should().Be(0);
        plan.Days.Should().Be(0);
        plan.IsEmpty.Should().BeFalse();
    }

    [Test]
    public void For_TheSameLoadout_IsEmptyAndOnlyChangedWeaponGroupsAreNot()
    {
        RefitPlan.For(Unit(), Fitted, Rates).IsEmpty.Should().BeTrue();

        var regrouped = RefitPlan.For(Unit(), Fitted with { WeaponGroups = [new WeaponGroup(true, [0, 2])] }, Rates);

        regrouped.IsEmpty.Should().BeFalse();
        regrouped.WeaponGroupsChanged.Should().BeTrue();
        regrouped.Mounts.Should().BeEmpty();
        regrouped.Cost.Should().Be(0);
    }

    [Test]
    public void For_AUnitOnTheDefaultGrouping_KeepsTheGroupsTheGameFillsIn()
    {
        var unit = new UnitInstance(1, "Creaker", Mech, 1, Fitted with { WeaponGroups = [] }, changes: Stripped);
        WeaponGroup[] defaults = [new(false, [0, 1, 2]), new(false, [])];

        var plan = RefitPlan.For(unit, Fitted with { WeaponGroups = [new(false, [0, 2]), new(false, [])] }, Rates, defaults);

        plan.IsEmpty.Should().BeTrue();
    }

    [Test]
    public void For_NumbersWeaponMountsWithoutTheRemovedOnes()
    {
        var plan = RefitPlan.For(Unit(Stripped), Fitted with { Weapons = [new WeaponFit(0, Gun)] }, Rates);

        plan.Mounts.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Mount = 2, Number = 2 });
    }
}
