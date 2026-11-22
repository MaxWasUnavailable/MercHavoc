using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Traits;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Variants;

public class VariantMountsTests
{
    private static Variant Parse(string variant, string availability = "market")
    {
        var file = VariantFile.Parse($$"""
            { "schemaVersion": 1, "chassis": "{{Mech}}", "variants": [ { "id": "mech-x", "designation": "Mech X", "availability": [ "{{availability}}" ], {{variant}} } ] }
            """, "mech.json");
        file.Errors.Should().BeEmpty();
        return file.Variants.Single();
    }

    private static Variant? Check(string variant, out IReadOnlyList<string> problems, string availability = "market") =>
        Parse(variant, availability).Checked(Catalog, TraitBook.Empty, out problems);

    [Test]
    public void Parse_ReadsMountChangesAndLockedItems()
    {
        var variant = Parse($$"""
            "weapons": [ { "mount": 0, "item": "{{Railgun}}", "locked": true }, { "mount": 1, "item": "{{Gun}}" } ],
            "modules": [ { "mount": 0, "slot": 0, "item": "{{Plate}}", "locked": true } ],
            "mounts": {
              "weapons": [ { "mount": 1, "types": [ "Ballistic", "Experimental" ], "modifiers": [ { "type": "RecoilModifier", "amount": 0.5 } ] } ],
              "modules": [ { "mount": 0, "slots": 3 } ]
            }
            """);

        variant.Loadout.Weapons.Should().Equal(new WeaponFit(0, Railgun), new WeaponFit(1, Gun));
        variant.Locked.Should().BeEquivalentTo(UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Railgun)], Modules = [new ModuleFit(0, 0, Plate)] });
        variant.Mounts.Should().BeEquivalentTo(new MountChanges(
            [new WeaponMountChange(1, null, ["Ballistic", "Experimental"], [new MountModifierSpec("RecoilModifier", 0.5)])],
            [new ModuleMountChange(0, null, 3)]));
    }

    [Test]
    public void Checked_FitsTheLoadoutToTheChangedMounts()
    {
        const string loadout = $$"""
            "weapons": [ { "mount": 1, "item": "{{Railgun}}" } ],
            "modules": [ { "mount": 0, "slot": 0, "item": "{{Plate}}" }, { "mount": 0, "slot": 2, "item": "{{Plate}}" }, { "mount": 1, "slot": 0, "item": "{{Plate}}" } ]
            """;

        Check(loadout, out var stockProblems).Should().BeNull();
        stockProblems.Should().HaveCount(3);

        var variant = Check(loadout + """
            , "mounts": {
              "weapons": [ { "mount": 1, "sizes": [ "Medium" ], "types": [ "Experimental" ] } ],
              "modules": [ { "mount": 0, "slots": 3 }, { "mount": 1, "type": "Body" } ]
            }
            """, out var problems);

        problems.Should().BeEmpty();
        variant!.Changes.Should().BeEquivalentTo(new ChassisChanges(
            [new WeaponMountOverride(1, new EquipmentMountSpec(["Medium"], ["Experimental"], [new MountModifierSpec("ReloadSpeed", 0.25)]))],
            [new ModuleMountOverride(0, new ModuleMountSpec(3, ["Armor", "System"], "Body")), new ModuleMountOverride(1, new ModuleMountSpec(1, ["Armor", "System"], "Body"))],
            UnitLoadout.Empty));
    }

    [Test]
    public void Checked_LocksAWeaponOnAMountOfItsOwnSizeAndType()
    {
        var variant = Check($$"""
            "weapons": [ { "mount": 0, "item": "{{Railgun}}", "locked": true } ]
            """, out var problems);

        problems.Should().BeEmpty();
        variant!.Changes.WeaponMounts.Should().BeEquivalentTo([new WeaponMountOverride(0, new EquipmentMountSpec(["Medium"], ["Experimental"]))]);
        variant.Changes.Locked.Weapons.Should().Equal(new WeaponFit(0, Railgun));
    }

    [Test]
    public void Checked_SpellsItemsAsTheGameDoes()
    {
        var variant = Check($$"""
            "weapons": [ { "mount": 0, "item": "{{Railgun.ToUpperInvariant()}}", "locked": true } ]
            """, out _);

        variant!.Loadout.Weapons.Should().Equal(new WeaponFit(0, Railgun));
        variant.Changes.Keeps(UnitLoadout.Empty with { Weapons = [new WeaponFit(0, Railgun)] }).Should().BeTrue();
    }

    [Test]
    public void Checked_ReportsChangesTheChassisOrTheGameDoesntHave()
    {
        Check("""
            "mounts": {
              "weapons": [ { "mount": 2, "types": [ "Ballistic" ] }, { "mount": 0, "sizes": [ "Huge" ], "types": [ "Laser" ], "modifiers": [ { "type": "Spin", "amount": 1 } ] } ],
              "modules": [ { "mount": 5, "slots": 2 }, { "mount": 0, "type": "Hangar" } ]
            }
            """, out var problems).Should().BeNull();

        problems.Should().BeEquivalentTo(
            "Variant 'mech-x': weapon mount 2 doesn't exist; the chassis has 2",
            "Variant 'mech-x': weapon mount 0: 'Huge' isn't an item size",
            "Variant 'mech-x': weapon mount 0: 'Laser' isn't an item type",
            "Variant 'mech-x': weapon mount 0: 'Spin' isn't a mount modifier",
            "Variant 'mech-x': module mount 5 doesn't exist; the chassis has 2",
            "Variant 'mech-x': module mount 0: 'Hangar' isn't a module mount type");
    }

    [Test]
    public void Checked_ARemovedWeaponMountTakesNothing()
    {
        var variant = Check($$"""
            "weapons": [ { "mount": 0, "item": "{{Gun}}" } ],
            "mounts": { "weapons": [ { "mount": 1, "removed": true } ] }
            """, out var problems);

        problems.Should().BeEmpty();
        variant!.Mounts.Weapons.Should().Equal(new WeaponMountChange(1, null, null, null, Removed: true));
        variant.Changes.WeaponMounts.Should().Equal(new WeaponMountOverride(1, EquipmentMountSpec.Removed));
        variant.Changes.RemovesWeaponMount(1).Should().BeTrue();
        variant.IsPlain.Should().BeFalse();

        var mounts = variant.Changes.Apply(MechMounts);
        mounts.Weapons[1].IsRemoved.Should().BeTrue();
        LoadoutCheck.Problems(UnitLoadout.Empty with { Weapons = [new WeaponFit(1, Gun)] }, mounts, Catalog, "Unit")
            .Should().Equal("Unit: weapon mount 1 is removed and takes no weapon");
    }

    [Test]
    public void Checked_RefusesItemsOnARemovedMountAndRemovingEveryMount()
    {
        Check($$"""
            "weapons": [ { "mount": 0, "item": "{{Gun}}" }, { "mount": 1, "item": "{{Railgun}}", "locked": true } ],
            "mounts": { "weapons": [ { "mount": 1, "removed": true } ] }
            """, out var onRemoved).Should().BeNull();
        Check("""
            "mounts": { "weapons": [ { "mount": 0, "removed": true }, { "mount": 1, "removed": true } ] }
            """, out var everyMount).Should().BeNull();

        onRemoved.Should().Equal("Variant 'mech-x': weapon mount 1 is removed and takes no weapon");
        everyMount.Should().Equal("Variant 'mech-x': every weapon mount is removed; at least one must remain");
    }

    [Test]
    public void Parse_RefusesARemovedMountThatAlsoChangesWhatItTakes()
    {
        var file = VariantFile.Parse($$"""
            { "schemaVersion": 1, "chassis": "{{Mech}}", "variants": [ { "id": "mech-x", "designation": "Mech X", "availability": [ "market" ],
              "mounts": { "weapons": [ { "mount": 1, "removed": true, "types": [ "Ballistic" ] } ] } } ] }
            """, "mech.json");

        file.Errors.Should().Equal("mech.json, variant 'mech-x': weapon mount 1 is removed; it takes no sizes, types or modifiers");
    }

    [Test]
    public void ScenarioUnits_CantLockItems()
    {
        var file = ScenarioFile.Parse($$"""
            { "schemaVersion": 1, "scenarios": [ { "id": "broke", "name": "Broke", "startingFunds": 0,
              "units": [ { "name": "Creaker", "chassis": "{{Mech}}", "weapons": [ { "mount": 0, "item": "{{Gun}}", "locked": true } ] } ] } ] }
            """);

        file.Errors.Should().Equal("Scenario 'broke', unit 'Creaker': only variants can lock items");
    }

    [Test]
    public void ScenarioUnitsOfAVariant_FitTheVariantsChangedMounts()
    {
        var variant = Check($$"""
            "weapons": [ { "mount": 0, "item": "{{Railgun}}", "locked": true } ]
            """, out _, "scenarios");
        var scenario = new StartingScenario("broke", "Broke", "", 0, [new UnitSpec("Creaker", "", 1, [], [], Variant: "mech-x")], []);

        scenario.Validate(Catalog, new VariantBook([variant!])).Should().BeEmpty();
        scenario.Resolve(Catalog, new VariantBook([variant!])).Roll(0).Units[0].Changes.Should().Be(variant!.Changes);
    }
}
