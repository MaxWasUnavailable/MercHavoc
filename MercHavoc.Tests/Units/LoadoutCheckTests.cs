using FluentAssertions;
using MercHavoc.Core.Units;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Units;

public class LoadoutCheckTests
{
    private static string[] Problems(UnitLoadout loadout) => [..LoadoutCheck.Problems(loadout, MechMounts, Catalog, "Unit")];

    [Test]
    public void Problems_IsEmptyForALoadoutThatFits()
    {
        var loadout = new UnitLoadout(
            [new WeaponFit(0, Rocket), new WeaponFit(1, Cannon)],
            [new ModuleFit(0, 0, Plate), new ModuleFit(0, 1, Plate), new ModuleFit(1, 0, Frame)],
            [new SupportFit(1, Mortar)],
            []);

        Problems(loadout).Should().BeEmpty();
    }

    [Test]
    public void Problems_ReportsItemsOfASizeOrTypeTheirMountDoesntTake()
    {
        var loadout = new UnitLoadout([new WeaponFit(0, Cannon), new WeaponFit(1, Rocket)], [new ModuleFit(1, 0, Plate)], [new SupportFit(0, Gun)], []);

        Problems(loadout).Should().BeEquivalentTo(
            "Unit: weapon mount 0 takes Portable items, not 'cannon-guid' (Light)",
            "Unit: weapon mount 1 takes Ballistic items, not 'rocket-guid' (Rocket)",
            "Unit: support slot 0 takes Artillery items, not 'gun-guid' (Ballistic)",
            "Unit: module mount 1 takes Structure modules, not 'plate-guid' (Armor)");
    }

    [Test]
    public void Problems_ReportsMissingMountsAndModulesThatDontFitTheirSlots()
    {
        var loadout = new UnitLoadout(
            [new WeaponFit(2, Gun)],
            [new ModuleFit(0, 1, Bulkhead), new ModuleFit(0, 0, Bulkhead), new ModuleFit(0, 1, Plate), new ModuleFit(5, 0, Plate)],
            [],
            []);

        Problems(loadout).Should().BeEquivalentTo(
            "Unit: weapon mount 2 doesn't exist; the chassis has 2",
            "Unit: 'bulkhead-guid' at module mount 0, slot 1 needs 2 slot(s); the mount has 2",
            "Unit: 'plate-guid' at module mount 0, slot 1 overlaps another module",
            "Unit: module mount 5 doesn't exist; the chassis has 2");
    }
}
