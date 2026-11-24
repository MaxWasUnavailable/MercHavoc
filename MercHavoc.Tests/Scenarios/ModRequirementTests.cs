using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Scenarios;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Forces;
using static MercHavoc.Tests.Scenarios.TestContent;

namespace MercHavoc.Tests.Scenarios;

public class ModRequirementTests
{
    private const string Jackal = "mod:jackal";

    private static readonly ContentCatalog Installed = new(
        AllItems().Append(new ContentItem(Jackal, ContentKind.Vehicle, Mounts: MechMounts, Modded: true)), ["ReloadSpeed"]);

    private static System.Collections.Generic.IEnumerable<ContentItem> AllItems() => new[]
    {
        new ContentItem(Mech, ContentKind.Vehicle, Mounts: MechMounts),
        new ContentItem(Gun, ContentKind.Equipment, "Ballistic", "Portable"),
        new ContentItem(Plate, ContentKind.Module, "Armor")
    };

    private static readonly ContentCatalog Missing = new(AllItems(), ["ReloadSpeed"]);

    private static string VariantFileJson(string chassis, string requires = "") => $$"""
        { "schemaVersion": 1, "chassis": "{{chassis}}", "variants": [
          { "id": "v1", "designation": "V-1", "availability": [ "market", "scenarios" ]{{requires}} } ] }
        """;

    private static VariantBook Book(string chassis, string requires = "") =>
        VariantBook.Parse([("v.json", VariantFileJson(chassis, requires))]);

    [Test]
    public void Problems_AcceptsModItemsAndRefusesTheRest()
    {
        ModRequirement.Problems([Jackal], "e", Jackal).Should().BeEmpty();
        ModRequirement.Problems(null, "e", Mech).Should().BeEmpty();
        ModRequirement.Problems(["jackal", "mod:", Jackal, Jackal], "e").Should().HaveCount(3);
        ModRequirement.Problems([], "e").Should().ContainSingle().Which.Should().Contain("empty");
        ModRequirement.Problems(null, "e", Jackal).Should().ContainSingle().Which.Should().Contain("needs \"requires\"");
    }

    [Test]
    public void IsExcluded_LeavesOutModdedItemsUnlessOptedIn()
    {
        ModRequirement.IsExcluded(false, Mech, []).Should().BeFalse();
        ModRequirement.IsExcluded(true, Jackal, []).Should().BeTrue();
        ModRequirement.IsExcluded(true, Jackal, ["MOD:Jackal"]).Should().BeFalse();
    }

    [Test]
    public void Catalog_AllowingHidesModdedItemsTheEntryDoesntRequire()
    {
        Installed.Missing([Jackal]).Should().BeEmpty();
        Missing.Missing([Jackal]).Should().Equal(Jackal);
        Installed.Allowing([]).TryGet(Jackal, out _).Should().BeFalse();
        Installed.Allowing([Jackal]).TryGet(Jackal, out _).Should().BeTrue();
        Installed.Allowing([]).TryGet(Mech, out _).Should().BeTrue();
    }

    [Test]
    public void Variant_UsesAnInstalledModdedChassisItRequires()
    {
        var book = Book(Jackal, """, "requires": ["mod:jackal"]""").Checked(Installed);

        book.Errors.Should().BeEmpty();
        book.Find("v1").Should().NotBeNull();
        book.OptedIn(VariantAvailability.Market).Should().Equal(Jackal);
    }

    [Test]
    public void Variant_IsSkippedWithoutAnErrorWhenItsModIsMissing()
    {
        var book = Book(Jackal, """, "requires": ["mod:jackal"]""").Checked(Missing);

        book.Errors.Should().BeEmpty();
        book.Find("v1").Should().BeNull();
        book.IsSkipped("v1").Should().BeTrue();
        book.Notes.Should().ContainSingle().Which.Should().Contain("mod:jackal").And.Contain("isn't installed");
    }

    [Test]
    public void Variant_NamingAModdedChassisWithoutRequiresIsAnError()
    {
        Book(Jackal).Errors.Should().ContainSingle().Which.Should().Contain("needs \"requires\"");
    }

    [Test]
    public void Variant_NamingAnUnknownChassisWithoutRequiresStaysAnError()
    {
        var book = Book("no-such-mech").Checked(Installed);

        book.Errors.Should().ContainSingle().Which.Should().Contain("unknown chassis");
        book.IsSkipped("v1").Should().BeFalse();
    }

    [Test]
    public void Variant_RequiringAnInstalledModDoesntExcuseATypoedChassis()
    {
        Book("no-such-mech", """, "requires": ["mod:jackal"]""").Checked(Installed).Errors.Should().ContainSingle().Which.Should().Contain("unknown chassis");
    }

    private static string ScenarioJson(string unit) => $$"""
        { "schemaVersion": 1, "scenarios": [ { "id": "s", "name": "S", "startingFunds": 1,
          "units": [ { "name": "Plain", "chassis": "{{Mech}}" }, {{unit}} ] } ] }
        """;

    private static readonly VariantBook ModdedVariants = Book(Jackal, """, "requires": ["mod:jackal"]""");

    [Test]
    public void Scenario_IsOfferedWhenAFixedUnitsModIsInstalled()
    {
        var scenario = ScenarioFile.Parse(ScenarioJson($$"""{ "name": "Mod", "chassis": "{{Jackal}}", "requires": ["mod:jackal"] }""")).Scenarios.Single();

        var check = scenario.Check(Installed);

        check.Errors.Should().BeEmpty();
        check.Offered.Should().BeTrue();
    }

    [Test]
    public void Scenario_IsHiddenWhenAFixedUnitsModIsMissing()
    {
        var scenario = ScenarioFile.Parse(ScenarioJson($$"""{ "name": "Mod", "chassis": "{{Jackal}}", "requires": ["mod:jackal"] }""")).Scenarios.Single();

        var check = scenario.Check(Missing);

        check.Offered.Should().BeFalse();
        check.Errors.Should().BeEmpty();
        check.Unavailable.Should().ContainSingle().Which.Should().Contain("mod:jackal");
    }

    [Test]
    public void Scenario_IsHiddenWhenAUnitsVariantWasSkippedForAMissingMod()
    {
        var scenario = ScenarioFile.Parse(ScenarioJson("""{ "name": "Mod", "variant": "v1" }""")).Scenarios.Single();

        var installed = scenario.Check(Installed, ModdedVariants.Checked(Installed));
        installed.Offered.Should().BeTrue();
        installed.Errors.Should().BeEmpty();
        var missing = scenario.Check(Missing, ModdedVariants.Checked(Missing));
        missing.Offered.Should().BeFalse();
        missing.Errors.Should().BeEmpty();
    }

    [Test]
    public void Scenario_NamingAnUnknownVariantStaysAnError()
    {
        var scenario = ScenarioFile.Parse(ScenarioJson("""{ "name": "Typo", "variant": "no-such" }""")).Scenarios.Single();

        var check = scenario.Check(Installed, ModdedVariants.Checked(Installed));

        check.Offered.Should().BeTrue();
        check.Errors.Should().ContainSingle().Which.Should().Contain("unknown variant 'no-such'");
    }

    [Test]
    public void Scenario_NamingAModdedChassisWithoutRequiresIsAParseError()
    {
        ScenarioFile.Parse(ScenarioJson($$"""{ "name": "Mod", "chassis": "{{Jackal}}" }""")).Errors.Should().ContainSingle().Which.Should().Contain("needs \"requires\"");
    }

    private static ContractContent Haven(string constable, ContentCatalog content)
    {
        var factions = FactionFixtures.Factions(json => json.Replace(
            """{ "id": "constable", "group": "Haven_Defense_Constable", "tier": 1, "roles": ["line"], "threat": 9 },""", constable));
        return ContractFixtures.Parse(ContractFixtures.Json, factions).Content!.Available(content, out _);
    }

    private const string ModdedConstable = """{ "id": "constable", "group": "Haven_Defense_Constable", "tier": 1, "roles": ["line"], "threat": 9, "requires": ["mod:jackal"] },""";

    [Test]
    public void Faction_IsNotOfferedAsATargetWhenItsCatalogueCantFillItsPatternsWithoutTheModdedEntries()
    {
        var content = Haven(ModdedConstable, Missing);
        var generator = new ContractGenerator(content, content.Templates, recipes: ForceRecipeFixtures.Content());

        generator.Withheld.Should().Equal(new WithheldTarget("gateway-raid", "haven"));
        content.Faction("haven")!.Units.Should().NotContain(u => u.Id == "constable");
    }

    [Test]
    public void Faction_IsOfferedWhenTheModIsInstalled()
    {
        var content = Haven(ModdedConstable, Installed);
        var generator = new ContractGenerator(content, content.Templates, recipes: ForceRecipeFixtures.Content());

        generator.Withheld.Should().BeEmpty();
        content.Faction("haven")!.Units.Should().Contain(u => u.Id == "constable");
    }

    [Test]
    public void Faction_AvailableLeavesOutSquadsThatNameDroppedUnits()
    {
        var faction = FactionFixtures.Factions(json => json.Replace("\"id\": \"slagger\",", "\"id\": \"slagger\", \"requires\": [\"mod:jackal\"],"))
            .Single(f => f.Id == "industrial");

        var available = faction.Available(Missing, out var notes);

        available.Squads.Should().BeEmpty();
        notes.Should().HaveCount(2);
    }

    [Test]
    public void Loot_EntriesRequiringAMissingModAreLeftOut()
    {
        var rules = DebriefFile.Parse($$"""
            { "schemaVersion": 1,
              "losses": { "recoveryChance": { "completed": 0.3, "failed": 0.1 }, "wreckCondition": 0.15, "itemSurvival": 0.5, "sectionItemSurvival": 0.6 },
              "salvage": { "piecesPerChassis": 3, "strippedCondition": 0.3, "wreckPieces": 1,
                "contractReward": [ { "chassisPiece": "{{Jackal}}", "weight": 1, "requires": ["{{Jackal}}"] }, { "item": "{{Gun}}", "weight": 1 } ] },
              "lootTables": { "Swarf": [ { "chassisPiece": "{{Jackal}}", "weight": 1, "requires": ["{{Jackal}}"] }, { "weight": 5 } ] } }
            """).Rules!;

        rules.Available(Installed).Salvage.ContractReward.Should().HaveCount(2);
        var missing = rules.Available(Missing);
        missing.Salvage.ContractReward.Should().ContainSingle().Which.Drop!.Id.Should().Be(Gun);
        missing.Loot.Tables["Swarf"].Should().ContainSingle().Which.Drop.Should().BeNull();
    }

    [Test]
    public void Loot_NamingAModdedItemWithoutRequiresIsAnError()
    {
        var file = DebriefFile.Parse($$"""
            { "schemaVersion": 1,
              "losses": { "recoveryChance": { "completed": 0.3, "failed": 0.1 }, "wreckCondition": 0.15, "itemSurvival": 0.5, "sectionItemSurvival": 0.6 },
              "salvage": { "piecesPerChassis": 3, "strippedCondition": 0.3, "wreckPieces": 1, "contractReward": [ { "chassisPiece": "{{Jackal}}", "weight": 1 } ] } }
            """);

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("needs \"requires\"");
    }
}
