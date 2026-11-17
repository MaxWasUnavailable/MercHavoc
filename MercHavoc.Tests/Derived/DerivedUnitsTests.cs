using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Derived;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Units;
using MercHavoc.Core.Variants;

namespace MercHavoc.Tests.Derived;

public class DerivedUnitsTests
{
    private const string Cannon = "cannon";
    private const string Pea = "pea";
    private const string Rocket = "rocket";
    private const string Plate = "plate";
    private const string Crate = "crate";
    private const string Heavy = "heavy-plate";

    private static readonly EquipmentMountSpec Ballistic = new(["Portable", "Light"], ["Ballistic"]);
    private static readonly EquipmentMountSpec RocketMount = new(["Light"], ["Rocket"]);

    private static readonly ContentItem[] Vanilla =
    [
        new(Cannon, ContentKind.Equipment, "Ballistic", "Light"),
        new(Pea, ContentKind.Equipment, "Ballistic", "Portable"),
        new(Rocket, ContentKind.Equipment, "Rocket", "Light"),
        new(Plate, ContentKind.Module, "Armor"),
        new(Crate, ContentKind.Module, "System"),
        new(Heavy, ContentKind.Module, "Armor", SlotCost: 2)
    ];

    private static readonly Dictionary<string, int> Prices = new()
    {
        [Cannon] = 300, [Pea] = 100, [Rocket] = 500, [Plate] = 200, [Crate] = 250, [Heavy] = 900
    };

    private static ChassisProfile Profile(string guid = "mod:jackal", MovementClass movement = MovementClass.Walker, int health = 300, int armor = 0,
        IReadOnlyList<EquipmentMountSpec>? weapons = null, IReadOnlyList<ModuleMountSpec>? modules = null) =>
        new(guid, "Jackal", movement, health, armor, new ChassisMounts(weapons ?? [Ballistic], modules ?? []));

    private static ContentCatalog Catalog(params ChassisProfile[] chassis) => new(
        Vanilla.Concat(chassis.Select(c => new ContentItem(c.Guid, ContentKind.Vehicle, Mounts: c.Mounts, Modded: true))));

    private static int? Price(string guid) => guid.StartsWith("mod:") ? 20000 : Prices.TryGetValue(guid, out var price) ? price : null;

    private static IReadOnlyList<DerivedEntry> Build(ChassisProfile profile, VariantBook? explicitVariants = null) =>
        DerivedUnits.Build([profile], Catalog(profile), Price, explicitVariants ?? VariantBook.Empty);

    [TestCase(1, 1)]
    [TestCase(360, 1)]
    [TestCase(361, 2)]
    [TestCase(575, 2)]
    [TestCase(576, 3)]
    [TestCase(1750, 3)]
    [TestCase(1751, 4)]
    [TestCase(9000, 4)]
    public void Tier_FollowsThePooledBands(int pool, int tier) => DerivedRules.Tier(pool).Should().Be(tier);

    [TestCase(0, 1)]
    [TestCase(20000, 10)]
    [TestCase(21500, 11)]
    [TestCase(2999, 1)]
    public void Threat_IsThePriceOverTwoThousandAtLeastOne(int price, int threat) => DerivedRules.Threat(price).Should().Be(threat);

    [Test]
    public void Roles_AWheeledLightChassisIsAScoutAndTechnical() =>
        DerivedRules.Roles(Profile(movement: MovementClass.Wheeled, health: 400, armor: 100)).Should().Equal("scout", "technical");

    [Test]
    public void Roles_ALightChassisIsAScout() =>
        DerivedRules.Roles(Profile(health: 200)).Should().Equal("scout");

    [Test]
    public void Roles_ACarrierWithFewMountsIsATransport() =>
        DerivedRules.Roles(Profile(movement: MovementClass.Tracked, health: 500, modules: [new ModuleMountSpec(DerivedRules.TransportSlots, [])]))
            .Should().Equal("transport");

    [Test]
    public void Roles_ACarrierWithManyMountsIsNotATransport() =>
        DerivedRules.Roles(Profile(movement: MovementClass.Tracked, health: 500, weapons: [Ballistic, Ballistic, Ballistic],
            modules: [new ModuleMountSpec(DerivedRules.TransportSlots, [])])).Should().NotContain("transport");

    [Test]
    public void Roles_ManyMountsOrSeveralRocketMountsAreFireSupport()
    {
        DerivedRules.Roles(Profile(health: 500, weapons: [Ballistic, Ballistic, Ballistic, Ballistic, Ballistic])).Should().Equal("fire-support");
        DerivedRules.Roles(Profile(health: 500, weapons: [RocketMount, RocketMount])).Should().Equal("fire-support");
        DerivedRules.Roles(Profile(health: 500, weapons: [RocketMount, Ballistic])).Should().Equal("line");
    }

    [Test]
    public void Roles_AHeavyChassisIsLineAndAssaultWhenArmed()
    {
        DerivedRules.Roles(Profile(health: 1500, armor: 100, weapons: [Ballistic, Ballistic])).Should().Equal("line", "assault");
        DerivedRules.Roles(Profile(health: 1500, armor: 100, weapons: [Ballistic])).Should().Equal("line");
    }

    [Test]
    public void Roles_AMediumChassisIsLine() => DerivedRules.Roles(Profile(health: 500)).Should().Equal("line");

    [TestCase("mod:Jackalope", "stock-jackalope")]
    [TestCase("mod:V-24 Pepperbox", "stock-v-24-pepperbox")]
    [TestCase("mod:__Odd  Name!", "stock-odd-name")]
    public void StockId_IsALowercaseSlugOfTheModId(string guid, string id) => DerivedUnits.StockId(guid).Should().Be(id);

    [Test]
    public void StockBuild_FillsEachMountWithTheCheapestFittingItem()
    {
        var mounts = new ChassisMounts([Ballistic, RocketMount, new EquipmentMountSpec(["Titan"], ["Ballistic"])], []);

        var loadout = StockBuild.Generate(mounts, Vanilla.Select(item => new StockItem(item, Prices[item.Guid])));

        loadout.Weapons.Should().Equal(new WeaponFit(0, Pea), new WeaponFit(1, Rocket));
    }

    [Test]
    public void StockBuild_FillsModuleSlotsWithEachModuleOnceCheapestFirst()
    {
        var mounts = new ChassisMounts([], [new ModuleMountSpec(4, []), new ModuleMountSpec(1, ["Armor"])]);

        var loadout = StockBuild.Generate(mounts, Vanilla.Select(item => new StockItem(item, Prices[item.Guid])));

        loadout.Modules.Should().Equal(new ModuleFit(0, 0, Plate), new ModuleFit(0, 1, Crate), new ModuleFit(0, 2, Heavy));
    }

    [Test]
    public void StockBuild_BreaksPriceTiesByIdentifier()
    {
        var twins = new[] { new StockItem(new ContentItem("b-gun", ContentKind.Equipment, "Ballistic", "Light"), 100), new StockItem(new ContentItem("a-gun", ContentKind.Equipment, "Ballistic", "Light"), 100) };

        StockBuild.Generate(new ChassisMounts([Ballistic], []), twins).Weapons.Should().Equal(new WeaponFit(0, "a-gun"));
    }

    [Test]
    public void Build_DerivesTierRolesThreatAndPrice()
    {
        var profile = Profile(movement: MovementClass.Wheeled, health: 400, armor: 100, weapons: [Ballistic, RocketMount]);

        var entry = Build(profile).Single();

        entry.Tier.Should().Be(2);
        entry.Roles.Should().Equal("scout", "technical");
        entry.ChassisPrice.Should().Be(20000);
        entry.StockPrice.Should().Be(20000 + Prices[Pea] + Prices[Rocket]);
        entry.Threat.Should().Be(DerivedRules.Threat(20600));
    }

    [Test]
    public void Build_GeneratesAStockVariantThatPassesTheLoadoutCheck()
    {
        var profile = Profile(weapons: [Ballistic, RocketMount], modules: [new ModuleMountSpec(2, [])]);

        var stock = Build(profile).Single().Stock;

        stock.Should().NotBeNull();
        stock!.Id.Should().Be("stock-jackal");
        stock.Chassis.Should().Be("mod:jackal");
        stock.Requires.Should().Equal("mod:jackal");
        stock.AppearsIn(VariantAvailability.Market).Should().BeTrue();
        stock.Loadout.Weapons.Should().Equal(new WeaponFit(0, Pea), new WeaponFit(1, Rocket));
        stock.Loadout.Modules.Should().Equal(new ModuleFit(0, 0, Plate), new ModuleFit(0, 1, Crate));
        LoadoutCheck.Problems(stock.Loadout, profile.Mounts, Catalog(profile), "stock").Should().BeEmpty();
    }

    [Test]
    public void Build_IsTheSameEachTime() =>
        Build(Profile(modules: [new ModuleMountSpec(3, [])])).Single().Stock!.Loadout.Should().BeEquivalentTo(
            Build(Profile(modules: [new ModuleMountSpec(3, [])])).Single().Stock!.Loadout);

    [Test]
    public void Build_AnExplicitVariantOverridesTheStockBuild()
    {
        var profile = Profile();
        var explicitBook = VariantBook.Parse([("jackal.json", """
            { "schemaVersion": 1, "chassis": "mod:jackal", "variants": [ { "id": "jackal-s1", "designation": "Jackal S-1", "availability": [ "market" ], "requires": [ "mod:jackal" ] } ] }
            """)]).Checked(Catalog(profile));
        explicitBook.All.Should().ContainSingle();

        var entry = Build(profile, explicitBook).Single();

        entry.IsOverridden.Should().BeTrue();
        entry.OverriddenBy.Should().Equal("jackal-s1");
        entry.Stock.Should().BeNull();
        entry.Tier.Should().Be(1);
    }

    [Test]
    public void Build_AChassisTheMarketCantPriceGetsNoStockBuild()
    {
        var entry = DerivedUnits.Build([Profile()], Catalog(Profile()), guid => Prices.GetValueOrDefault(guid), VariantBook.Empty).Single();

        entry.Stock.Should().BeNull();
        entry.ChassisPrice.Should().BeNull();
        entry.Problems.Should().ContainSingle().Which.Should().Contain("doesn't trade");
    }

    [Test]
    public void Build_LeavesOutItemsTheMarketDoesNotTrade()
    {
        var entry = DerivedUnits.Build([Profile()], Catalog(Profile()), guid => guid == Pea ? null : Price(guid), VariantBook.Empty).Single();

        entry.Stock!.Loadout.Weapons.Should().Equal(new WeaponFit(0, Cannon));
    }

    [Test]
    public void CatalogueUnit_FieldsTheStockVariantWithTheDerivedTierRolesAndThreat()
    {
        var entry = Build(Profile()).Single();

        entry.AsCatalogueUnit().Should().BeEquivalentTo(new CatalogueUnit("stock-jackal", ForceUnit.OfVariant("stock-jackal"), 1, entry.Tier, entry.Roles,
            entry.Threat, Requires: ["mod:jackal"]));
        Build(Profile(), VariantBook.Parse([("jackal.json", """
            { "schemaVersion": 1, "chassis": "mod:jackal", "variants": [ { "id": "jackal-s1", "designation": "Jackal S-1", "availability": [ "market" ], "requires": [ "mod:jackal" ] } ] }
            """)]).Checked(Catalog(Profile()))).Single().AsCatalogueUnit().Should().BeNull();
    }
}
