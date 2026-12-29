using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Variants;
using MercHavoc.Tests.Variants;

namespace MercHavoc.Tests.Factions;

public class FactionFileTests
{
    [Test]
    public void Parse_ReadsEmploymentRelationsAndCatalogues()
    {
        var file = FactionFile.Parse(FactionFixtures.Files());

        file.Errors.Should().BeEmpty();
        var factions = file.Factions!;
        factions.Select(f => f.Id).Should().Equal("industrial", "haven", "militia", "broker");
        var militia = factions.Single(f => f.Id == "militia");
        militia.Employment.Should().Be(new FactionEmployment(1.0, 3));
        militia.Opposition.Should().Be(new FactionOpposition(4, 0, null));
        militia.IsHostileTo("haven").Should().BeTrue();
        var industrial = factions.Single(f => f.Id == "industrial");
        industrial.IsEmployer.Should().BeFalse();
        industrial.Opposition.Should().BeNull();
        industrial.IsHostileTo("haven").Should().BeFalse();
        industrial.Relations["haven"].Should().Be(FactionRelation.Allied);
        industrial.Unit("workhands").Should().BeEquivalentTo(new CatalogueUnit("workhands", "Industrial_Defense_Workhand_Small", 3, 1, ["swarm"], 24));
        industrial.Unit("scavenger")!.Should().BeEquivalentTo(new { MinDifficulty = 7, MaxPerForce = 1 });
        industrial.Squads.Should().ContainSingle().Which.Should().BeEquivalentTo(new CatalogueSquad("duel-pair", ["duel-2"], ["slagger", "bastion", "lifter"]));
    }

    [Test]
    public void EveryShippedFaction_HasAnEmblem() => FactionFixtures.ShippedFactions().Should().OnlyContain(f => f.Emblem != null);

    [Test]
    public void Parse_ReportsBadEntriesAndReferences()
    {
        var file = FactionFile.Parse(FactionFixtures.Files(json => json
            .Replace("\"roles\": [\"scout\"]", "\"roles\": [\"sniper\"]")
            .Replace("\"tier\": 4", "\"tier\": 5")
            .Replace("[\"slagger\", \"bastion\", \"lifter\"]", "[\"slagger\", \"auger\"]")
            .Replace("\"broker\": \"hostile\"", "\"broker\": \"friendly\"")
            .Replace("{ \"standingLoss\": 4 }", "{ \"standingLoss\": 4, \"recoveryDays\": 0 }")
            .Replace("\"haven\": \"hostile\" }", "\"pirates\": \"hostile\" }")));

        file.Factions.Should().BeNull();
        file.Errors.Should().HaveCount(7)
            .And.Contain(e => e.Contains("'militia'") && e.Contains("recoveryDays"))
            .And.Contain(e => e.Contains("'swarf'") && e.Contains("sniper"))
            .And.Contain(e => e.Contains("'scavenger'") && e.Contains("tier"))
            .And.Contain(e => e.Contains("duel-pair") && e.Contains("auger"))
            .And.Contain(e => e.Contains("haven.json") && e.Contains("friendly"))
            .And.Contain(e => e.Contains("'militia'") && e.Contains("pirates"))
            .And.Contain(e => e.Contains("'broker'") && e.Contains("pirates"));
    }

    [Test]
    public void Parse_ReportsAStandingLossOfTheEmployment()
    {
        var file = FactionFile.Parse(FactionFixtures.Files(json => json.Replace("\"standingGain\": 3 }", "\"standingGain\": 3, \"standingLoss\": 2 }")));

        file.Factions.Should().BeNull();
        file.Errors.Should().ContainSingle(e => e.Contains("militia.json") && e.Contains("standingLoss"));
    }

    [Test]
    public void Parse_ReadsTheUnitTierOfAGroup()
    {
        var file = FactionFile.Parse(FactionFixtures.Files(json => json.Replace("\"units\": 4, \"tier\": 2,", "\"units\": 4, \"tier\": 2, \"unitTier\": 1,")));

        var industrial = file.Factions!.Single(f => f.Id == "industrial");
        industrial.Unit("riot-group").Should().BeEquivalentTo(new { Tier = 2, UnitTier = 1 });
        industrial.Unit("bastion").Should().BeEquivalentTo(new { Tier = 3, UnitTier = 3 });
    }

    [TestCase("\"units\": 4, \"tier\": 2,", 0)]
    [TestCase("\"units\": 4, \"tier\": 2,", 2)]
    [TestCase("\"group\": \"Industrial_Attack_Slagger\", \"tier\": 3,", 1)]
    public void Parse_ReportsAUnitTierThatIsntBelowTheTierOfAGroup(string unit, int unitTier) =>
        FactionFile.Parse(FactionFixtures.Files(json => json.Replace(unit, $"{unit} \"unitTier\": {unitTier},"))).Errors
            .Should().ContainSingle().Which.Should().Contain("unitTier");

    [Test]
    public void Parse_ReportsAFactionIdUsedTwice()
    {
        var file = FactionFile.Parse(FactionFixtures.Files().Append(("copy.json", FactionFixtures.Militia)));

        file.Errors.Should().ContainSingle().Which.Should().Contain("'militia'").And.Contain("2 files");
    }

    [Test]
    public void Parse_ReadsVariantUnits()
    {
        var file = FactionFile.Parse(FactionFixtures.HumanFiles(), FactionFixtures.Variants);

        file.Errors.Should().BeEmpty();
        var raiders = file.Factions!.Single(f => f.Id == "raiders");
        raiders.Unit("badger").Should().BeEquivalentTo(new { Variant = "badger-g2", Group = ForceUnit.OfVariant("badger-g2"), Units = 1, Tier = 1, Threat = 0 });
        raiders.Unit("buster")!.Threat.Should().Be(60);
        raiders.DrawsModdedUnits.Should().BeTrue();
        raiders.FieldsVariants.Should().BeTrue();
        file.Factions!.Single(f => f.Id == "industrial").Should().BeEquivalentTo(new { FieldsVariants = false, DrawsModdedUnits = false });
        file.Factions!.Single(f => f.Id == "militia").IsHostileTo("raiders").Should().BeTrue();
    }

    [TestCase("the Militia", "Militia")]
    [TestCase("the raiders", "Raiders")]
    [TestCase("HIVE", "Planetary Militia")]
    [TestCase(null, "Planetary Militia")]
    public void Label_IsTheShortNameWithoutItsArticle_OrTheNameWhenThereIsNone(string? shortName, string label) =>
        (FactionFixtures.HumanFactions().Single(f => f.Id == "militia") with { Short = shortName }).Label.Should().Be(label);

    [Test]
    public void Label_TellsTheShippedFactionsApart()
    {
        var factions = FactionFixtures.ShippedFactions();

        factions.Select(f => f.Label).Should().OnlyHaveUniqueItems();
        factions.Where(f => f.Id.StartsWith("hive-")).Select(f => f.Label).Should().Contain(["HIVE Haven", "HIVE Industrial"]);
    }

    [Test]
    public void Parse_ReadsTheShortName()
    {
        string Short(string value) => $"\"name\": \"Planetary Militia\", \"short\": \"{value}\"";

        var file = FactionFile.Parse(FactionFixtures.Files(json => json.Replace("\"name\": \"Planetary Militia\"", Short("the Militia"))));
        file.Factions!.Select(f => f.Short).Should().Equal(null, null, "the Militia", null);

        FactionFile.Parse(FactionFixtures.Files(json => json.Replace("\"name\": \"Planetary Militia\"", Short(" "))))
            .Errors.Should().ContainSingle().Which.Should().Contain("short name");
    }

    [Test]
    public void Parse_ReadsWhetherTheNameIsPlural()
    {
        var factions = FactionFile.Parse(FactionFixtures.HumanFiles(), FactionFixtures.Variants).Factions!;

        factions.Where(f => f.Plural).Select(f => f.Id).Should().Equal("raiders");
    }

    [Test]
    public void Parse_ReadsTheVehicleDamageFactorWithTheDefaultForFactionsWithoutOne()
    {
        var factions = FactionFile.Parse(FactionFixtures.HumanFiles(), FactionFixtures.Variants).Factions!;

        factions.Single(f => f.Id == "raiders").VehicleDamage.At(5).Should().Be(0.4);
        factions.Single(f => f.Id == "militia").VehicleDamage.At(5).Should().Be(Faction.DefaultVehicleDamage);
    }

    [TestCase(1, 0.1)]
    [TestCase(5, 0.1)]
    [TestCase(6, 0.2)]
    [TestCase(8, 0.4)]
    [TestCase(10, 0.4)]
    public void Parse_ReadsAFactorByDifficultyOnALineBetweenItsDifficultiesAndLevelOutsideThem(int difficulty, double expected)
    {
        var factions = FactionFile.Parse(FactionFixtures.HumanFiles(json => json.Replace("\"vehicleDamage\": 0.4",
            "\"vehicleDamage\": { \"8\": 0.4, \"5\": 0.1 }")), FactionFixtures.Variants).Factions!;

        factions.Single(f => f.Id == "raiders").VehicleDamage.At(difficulty).Should().BeApproximately(expected, 1e-9);
    }

    [TestCase("\"vehicleDamage\": 0", "vehicleDamage")]
    [TestCase("\"vehicleDamage\": {}", "vehicleDamage")]
    [TestCase("\"vehicleDamage\": { \"11\": 0.4 }", "vehicleDamage")]
    [TestCase("\"forceSize\": 0.4", "forceSize")]
    [TestCase("\"forceSize\": { \"1\": 1, \"10\": 3.5 }", "forceSize")]
    [TestCase("\"weaponDamage\": { \"Cannon\": 0 }", "'Cannon'")]
    [TestCase("\"weaponDamage\": { \" \": 2 }", "weaponDamage")]
    [TestCase("\"unitHealth\": 0", "unitHealth")]
    public void Parse_ReportsFactorsOutOfRange(string field, string named)
    {
        var file = FactionFile.Parse(FactionFixtures.HumanFiles(json => json.Replace("\"vehicleDamage\": 0.4", field)), FactionFixtures.Variants);

        file.Errors.Should().ContainSingle().Which.Should().Contain("'raiders'").And.Contain(named);
    }

    [Test]
    public void Parse_ReadsTheFactorsOnUnitGroupsWhichBossesDontTake()
    {
        var factions = FactionFile.Parse(FactionFixtures.Files(json => json.Replace("\"name\": \"HIVE Industrial\"",
            "\"name\": \"HIVE Industrial\", \"unitHealth\": 1.5, \"weaponDamage\": { \"Slag\": 2, \"SlagRapid\": 4 }"))).Factions!;

        var industrial = factions.Single(f => f.Id == "industrial");
        industrial.WeaponDamageOf("Industrial_Defense_Lifter", "Slag_Small").Should().Be(2);
        industrial.WeaponDamageOf("Industrial_Defense_Lifter", "SlagRapid_1").Should().Be(4);
        industrial.WeaponDamageOf("Industrial_Defense_Lifter", "Cannon").Should().Be(1);
        industrial.UnitHealthOf("Industrial_Defense_Lifter").Should().Be(1.5);
        industrial.WeaponDamageOf("Industrial_Reinforcement_Scavenger", "Slag_Small").Should().Be(1);
        industrial.UnitHealthOf("Industrial_Reinforcement_Scavenger").Should().Be(1);
        factions.Single(f => f.Id == "haven").UnitHealthOf("Haven_Defense_Constable").Should().Be(1);
    }

    [Test]
    public void Parse_ReadsTheMarketBlockOfAnEmployer()
    {
        const string market = "\"market\": { \"exclusiveFromTier\": 3, \"offers\": [\"variant:x\", \"gun-guid\"] }, \"employment\"";
        var factions = FactionFile.Parse(FactionFixtures.HumanFiles(json => json.Contains("\"militia\", \"name\"") ? json.Replace("\"employment\"", market) : json),
            FactionFixtures.Variants).Factions!;

        factions.Single(f => f.Id == "militia").Market.Should().BeEquivalentTo(new FactionMarket(3, ["variant:x", "gun-guid"]));
        factions.Single(f => f.Id == "raiders").Market.Should().BeNull();
    }

    [TestCase("\"market\": { \"exclusiveFromTier\": 5 }, \"employment\"", "exclusiveFromTier")]
    [TestCase("\"market\": { \"exclusiveFromTier\": 3, \"offers\": [\"a\", \"a\"] }, \"employment\"", "offers")]
    public void Parse_ReportsABadMarketBlock(string block, string problem) =>
        FactionFile.Parse(FactionFixtures.HumanFiles(json => json.Contains("\"militia\", \"name\"") ? json.Replace("\"employment\"", block) : json), FactionFixtures.Variants)
            .Errors.Should().ContainSingle().Which.Should().Contain("'militia'").And.Contain(problem);

    [Test]
    public void Parse_ReportsAMarketBlockOfAFactionThatHiresNoOne() =>
        FactionFile.Parse(FactionFixtures.HumanFiles(json => json.Replace("\"plural\": true,", "\"plural\": true, \"market\": { \"exclusiveFromTier\": 3 },")), FactionFixtures.Variants)
            .Errors.Should().ContainSingle().Which.Should().Contain("'raiders'").And.Contain("employer");

    [Test]
    public void Parse_ReadsTheRecipeFactors()
    {
        var factions = FactionFile.Parse(FactionFixtures.HumanFiles(json => json
            .Replace("\"vehicleDamage\": 0.4", "\"vehicleDamage\": 0.4, \"recipes\": { \"endless-waves\": 2.5, \"garrison\": 0 }")), FactionFixtures.Variants).Factions!;

        var raiders = factions.Single(f => f.Id == "raiders");
        raiders.RecipeFactor("endless-waves").Should().Be(2.5);
        raiders.RecipeFactor("garrison").Should().Be(0);
        raiders.RecipeFactor("duel").Should().Be(1);
        factions.Single(f => f.Id == "militia").RecipeFactor("garrison").Should().Be(1);
    }

    [TestCase("-1")]
    [TestCase("101")]
    public void Parse_ReportsARecipeFactorOutOfRange(string factor)
    {
        var file = FactionFile.Parse(FactionFixtures.HumanFiles(json => json
            .Replace("\"vehicleDamage\": 0.4", $"\"vehicleDamage\": 0.4, \"recipes\": {{ \"garrison\": {factor} }}")), FactionFixtures.Variants);

        file.Errors.Should().ContainSingle().Which.Should().Contain("'raiders'").And.Contain("'garrison'").And.Contain("from 0 to 100");
    }

    [Test]
    public void Parse_ReadsTheFightingDistanceOfAFactionAndItsUnits()
    {
        var factions = FactionFile.Parse(FactionFixtures.HumanFiles(json => json
            .Replace("\"vehicleDamage\": 0.4", "\"vehicleDamage\": 0.4, \"fightingDistance\": 15")
            .Replace("\"id\": \"jackrabbit\",", "\"id\": \"jackrabbit\", \"fightingDistance\": 48,")), FactionFixtures.Variants).Factions!;

        var raiders = factions.Single(f => f.Id == "raiders");
        raiders.FightingDistance.Should().Be(15);
        raiders.FightingDistanceOf("Jackrabbit-R1").Should().Be(48);
        raiders.FightingDistanceOf("badger-g2").Should().Be(15);
        raiders.FightingDistanceOf("not-in-the-catalogue").Should().Be(15);
        factions.Single(f => f.Id == "militia").FightingDistance.Should().Be(FightingDistance.Default);
    }

    [Test]
    public void Parse_ReportsBadFightingDistances()
    {
        var file = FactionFile.Parse(FactionFixtures.HumanFiles(json => json
            .Replace("\"vehicleDamage\": 0.4", "\"vehicleDamage\": 0.4, \"fightingDistance\": 61")
            .Replace("\"id\": \"scout-car\",", "\"id\": \"scout-car\", \"fightingDistance\": 0,")
            .Replace("\"id\": \"constable\",", "\"id\": \"constable\", \"fightingDistance\": 20,")
            .Replace("\"id\": \"uhlan\", \"variant\": \"uhlan-r1\",", "\"id\": \"uhlan\", \"variant\": \"jackrabbit-r1\", \"fightingDistance\": 20,")), FactionFixtures.Variants);

        file.Errors.Should().HaveCount(4)
            .And.Contain(e => e.Contains("'raiders': fightingDistance must be from 5 to 60"))
            .And.Contain(e => e.Contains("'scout-car': fightingDistance must be from 5 to 60"))
            .And.Contain(e => e.Contains("'constable'") && e.Contains("only a variant unit"))
            .And.Contain(e => e.Contains("'jackrabbit', 'uhlan'") && e.Contains("same variant"));
    }

    [Test]
    public void Parse_ReportsBadVariantUnits()
    {
        var file = FactionFile.Parse(FactionFixtures.HumanFiles(json => json
            .Replace("\"variant\": \"technical-b1\"", "\"variant\": \"no-such\"")
            .Replace("\"id\": \"badger\",", "\"id\": \"badger\", \"group\": \"Haven_Defense_Constable\",")
            .Replace("\"id\": \"uhlan\",", "\"id\": \"uhlan\", \"units\": 2,")
            .Replace("\"roles\": [\"scout\"] }", "\"roles\": [\"scout\"], \"threat\": 0 }")
            .Replace("\"id\": \"constable\", \"group\": \"Haven_Defense_Constable\", \"tier\": 1, \"roles\": [\"line\"], \"threat\": 9 }",
                "\"id\": \"constable\", \"group\": \"Haven_Defense_Constable\", \"tier\": 1, \"roles\": [\"line\"] }")), FactionFixtures.Variants);

        file.Factions.Should().BeNull();
        file.Errors.Should().HaveCount(5)
            .And.Contain(e => e.Contains("'scout-car'") && e.Contains("left out to take the variant's price"))
            .And.Contain(e => e.Contains("'constable'") && e.Contains("threat must be at least 1"))
            .And.Contain(e => e.Contains("'technical'") && e.Contains("unknown variant 'no-such'"))
            .And.Contain(e => e.Contains("'badger'") && e.Contains("a variant or an import"))
            .And.Contain(e => e.Contains("'uhlan'") && e.Contains("one vehicle"));
    }

    [Test]
    public void Parse_ReadsImportedUnits()
    {
        var import = FactionFixtures.Files(json => json.Replace("\"group\": \"Industrial_Reinforcement_Scavenger\"", "\"import\": \"scavenger-2arms\""));
        var both = FactionFixtures.Files(json => json.Replace("\"group\": \"Industrial_Reinforcement_Scavenger\"", "\"group\": \"Scavenger\", \"import\": \"scavenger-2arms\""));

        var industrial = FactionFile.Parse(import).Factions!.Single(f => f.Id == "industrial");
        industrial.Unit("scavenger")!.Should().BeEquivalentTo(new { Import = "scavenger-2arms", Variant = (string?)null, Group = ForceUnit.OfImport("scavenger-2arms"), Threat = 200 });
        var none = FactionFixtures.Files(json => json.Replace("\"group\": \"Industrial_Reinforcement_Scavenger\", ", ""));
        var two = FactionFixtures.Files(json => json.Replace("\"group\": \"Industrial_Reinforcement_Scavenger\"", "\"import\": \"scavenger-2arms\", \"units\": 2"));
        FactionFile.Parse(both).Errors.Should().ContainSingle().Which.Should().Contain("'scavenger'").And.Contain("just one");
        FactionFile.Parse(none).Errors.Should().ContainSingle().Which.Should().Contain("'scavenger'").And.Contain("just one");
        FactionFile.Parse(two).Errors.Should().ContainSingle().Which.Should().Contain("'scavenger'").And.Contain("one unit");
    }

    [Test]
    public void Importing_LeavesOutTheUnitsThatCantBeImported()
    {
        var industrial = FactionFile.Parse(FactionFixtures.Files(json => json
                .Replace("\"group\": \"Industrial_Reinforcement_Scavenger\"", "\"import\": \"scavenger-2arms\"")
                .Replace("\"slagger\", \"bastion\", \"lifter\"", "\"scavenger\"")))
            .Factions!.Single(f => f.Id == "industrial");

        industrial.Importing(_ => true, out var none).Should().BeSameAs(industrial);
        none.Should().BeEmpty();
        var without = industrial.Importing(_ => false, out var notes);
        without.Units.Should().BeEquivalentTo(industrial.Units.Where(u => u.Id != "scavenger"));
        without.Squads.Should().BeEmpty();
        notes.Should().HaveCount(2).And.Contain(n => n.Contains("'scavenger'") && n.Contains("'scavenger-2arms'"));
    }

    [Test]
    public void Fielding_PricesTheVariantsLeavesOutTheUnspawnableAndAddsTheDrawnModdedUnits()
    {
        var factions = FactionFile.Parse(FactionFixtures.HumanFiles(), FactionFixtures.Variants).Factions!;
        var modded = new CatalogueUnit("stock-jackal", ForceUnit.OfVariant("stock-jackal"), 1, 2, ["scout"], 15);
        var unspawnable = new CatalogueUnit("stock-gone", ForceUnit.OfVariant("stock-gone"), 1, 2, ["scout"], 15);
        var raiders = factions.Single(f => f.Id == "raiders");
        var industrial = factions.Single(f => f.Id == "industrial");
        var prices = new Dictionary<string, int>(FactionFixtures.Prices.Where(p => p.Key != "uhlan-r1").ToDictionary(p => p.Key, p => p.Value));

        var fielding = raiders.Fielding(id => id is not ("jackrabbit-r1" or "stock-gone"), FactionFixtures.PriceOf(prices), [modded, unspawnable], out var notes);

        fielding.Units.Select(u => u.Id).Should().BeEquivalentTo("technical", "scout-car", "badger", "buster", "stock-jackal");
        fielding.Units.Select(u => u.Threat).Should().Equal(10, 8, 14, 60, 15);
        notes.Should().HaveCount(2)
            .And.Contain(n => n.Contains("'jackrabbit'") && n.Contains("can't be spawned"))
            .And.Contain(n => n.Contains("'uhlan'") && n.Contains("doesn't price"));
        industrial.Fielding(_ => false, _ => null, [modded], out var none).Should().BeSameAs(industrial);
        none.Should().BeEmpty();
    }

    [Test]
    public void ShippedFactions_TakeEveryVariantThreatTheySetNoneForFromThePrice()
    {
        var parsed = FactionFile.Parse(FactionFixtures.ShippedFiles(), ShippedVariants()).Factions!;

        foreach (var faction in parsed.Where(f => f.FieldsVariants))
        {
            var priced = faction.Units.Where(u => u.Threat == 0).Select(u => u.Id).ToList();
            var fielded = faction.Fielding(_ => true, FactionFixtures.PriceOf(FactionFixtures.ShippedPrices), [], out _);
            fielded.Units.Where(u => priced.Contains(u.Id))
                .Should().OnlyContain(u => u.Threat == PriceThreat.Of(FactionFixtures.ShippedPrices[u.Variant!]));
        }
    }

    [Test]
    public void ShippedFactions_FieldEveryEntry_ItsVariantOnTheMarketOrItsThreatSet()
    {
        var market = VariantFixtures.ShippedBook().All.Where(v => v.AppearsIn(VariantAvailability.Market)).Select(v => v.Id).ToList();
        var parsed = FactionFile.Parse(FactionFixtures.ShippedFiles(), ShippedVariants()).Factions!;

        FactionFixtures.ShippedPrices.Keys.Should().OnlyContain(id => market.Contains(id), "the market prices only the variants it sells");
        foreach (var faction in parsed.Where(f => f.FieldsVariants))
        {
            faction.Fielding(_ => true, FactionFixtures.PriceOf(FactionFixtures.ShippedPrices), [], out var notes);
            notes.Should().BeEmpty($"{faction.Id} fields every entry");
        }
    }

    [Test]
    public void ShippedFactions_FieldEveryVariantInOneFactionOnly()
    {
        var parsed = FactionFile.Parse(FactionFixtures.ShippedFiles(), ShippedVariants()).Factions!;

        parsed.SelectMany(f => f.Units).Where(u => u.Variant != null)
            .GroupBy(u => u.Variant).Where(g => g.Count() > 1).Select(g => g.Key)
            .Should().BeEmpty("a build belongs to one faction");
    }

    [Test]
    public void ShippedFactions_LeaveTheMarketOnlyDragonderToTheMarket()
    {
        var parsed = FactionFile.Parse(FactionFixtures.ShippedFiles(), ShippedVariants()).Factions!;

        VariantFixtures.ShippedBook().Find("dragonder-s4")!.Availability.Should().Equal(VariantAvailability.Market);
        parsed.SelectMany(f => f.Units).Select(u => u.Variant).Should().NotContain("dragonder-s4");
    }

    [Test]
    public void ShippedFactions_FieldTheirBossesFromTheirDifficulties()
    {
        var parsed = FactionFile.Parse(FactionFixtures.ShippedFiles(), ShippedVariants()).Factions!;

        parsed.Where(f => f.FieldsVariants).SelectMany(f => f.Units.Where(u => u.Tier == 4).Select(u => (f.Id, u.Variant, u.MinDifficulty)))
            .Should().BeEquivalentTo(new[]
            {
                ("militia", "conqueror-hbt-s4", 8), ("uee", "valkyr-e1", 7), ("uee", "valkyr-l3", 8), ("uee", "valkyr-d4", 8), ("coalition", "rex-r4", 7), ("coalition", "rex-r3", 8),
                ("raiders", "marauder-s4", 8), ("raiders", "marauder-h1", 8)
            });
        parsed.Where(f => f.FieldsVariants).SelectMany(f => f.Units).Where(u => u.Tier == 4).Should().OnlyContain(u => u.Roles.Contains("boss"));
        parsed.Single(f => f.Id == "hive-haven").Unit("mixed-small")!.Tier.Should().Be(3);
    }

    [Test]
    public void ShippedFactions_FieldTheEnergyShieldAndHeavyWeaponBuildsFromTheirDifficulties()
    {
        var parsed = FactionFile.Parse(FactionFixtures.ShippedFiles(), ShippedVariants()).Factions!;
        var builds = new[] { "ht-e28-d4", "hev-e-l4", "ht-c32-d4", "photon-d4", "mathilde-h-r4", "mathilde-h-b5", "mathilde-t4", "fury-x4", "fury-x5", "lancer-k4", "mr-riggs-k4" };

        parsed.Where(f => f.FieldsVariants).SelectMany(f => f.Units.Where(u => builds.Contains(u.Variant)).Select(u => (f.Id, u.Variant, u.Tier, u.MinDifficulty, u.MaxPerForce)))
            .Should().BeEquivalentTo(new (string, string?, int, int, int?)[]
            {
                ("uee", "ht-e28-d4", 2, 3, null), ("uee", "hev-e-l4", 2, 3, null), ("uee", "ht-c32-d4", 3, 5, null), ("uee", "photon-d4", 3, 6, null),
                ("militia", "mathilde-h-r4", 3, 4, null), ("militia", "mathilde-h-b5", 3, 4, null), ("militia", "mathilde-t4", 3, 5, null),
                ("coalition", "fury-x4", 3, 6, null), ("coalition", "fury-x5", 3, 6, null),
                ("raiders", "lancer-k4", 3, 4, null), ("raiders", "mr-riggs-k4", 3, 5, null)
            });
    }

    private static IReadOnlyCollection<string> ShippedVariants() => VariantFixtures.ShippedBook().All.Select(v => v.Id).ToList();

    [Test]
    public void ShippedFiles_ParseAndLeaveTheMisleadingGroupsOut()
    {
        var file = FactionFile.Parse(FactionFixtures.ShippedFiles(), ShippedVariants());

        file.Errors.Should().BeEmpty();
        var factions = file.Factions!;
        var groups = factions.SelectMany(f => f.Units).Where(u => u.Variant == null).Select(u => u.Group).ToList();
        groups.Should().OnlyHaveUniqueItems().And.NotContain("Haven_Defense_Warden");
        factions.Single(f => f.Id == "hive-industrial").Unit("scavenger-rk")!.Roles.Should().Equal("boss");
        factions.Single(f => f.Id == "hive-haven").Unit("warden")!.Group.Should().Be("Haven_Reinforcement_Warden");
        factions.Where(f => f.Units.Count > 0 && !f.FieldsVariants).Select(f => f.Id).Should().BeEquivalentTo("hive-industrial", "hive-haven");
        factions.Where(f => f.FieldsVariants).Should().OnlyContain(f => f.Units.All(u => u.Variant != null) && f.DrawsModdedUnits)
            .And.Subject.Select(f => f.Id).Should().BeEquivalentTo("militia", "uee", "coalition", "raiders");
        factions.Where(f => f.FieldsVariants).Should().OnlyContain(f => f.VehicleDamage.Points.Values.All(factor => factor < 1));
        factions.Where(f => f.IsEmployer).Should().HaveCount(6)
            .And.OnlyContain(f => f.IsHostileTo("hive-industrial") && f.IsHostileTo("hive-haven"));
        factions.Where(f => f.IsEmployer && f.Id != "hive-broker").Should().OnlyContain(f => f.IsHostileTo("raiders"));
    }
}
