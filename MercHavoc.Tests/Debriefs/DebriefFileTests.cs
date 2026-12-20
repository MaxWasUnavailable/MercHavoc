using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;

namespace MercHavoc.Tests.Debriefs;

public class DebriefFileTests
{
    private static string File(string hound = """{ "item": "gun-guid", "weight": 2 }, { "chassisPiece": "mech-guid", "weight": 1 }, { "weight": 1 }""") => $$"""
        {
          // Comments are allowed.
          "schemaVersion": 1,
          "losses": { "recoveryChance": { "completed": 0.3, "failed": 0.1 }, "wreckCondition": 0.15, "itemSurvival": 0.5, "sectionItemSurvival": 0.6 },
          "salvage": { "piecesPerChassis": 3, "chassisPieces": { "MECH-GUID": 4 }, "strippedCondition": 0.3, "contractReward": [ { "weight": 1 } ], "wreckPieces": 2 },
          "lootTables": { "Hound": [ {{hound}} ] }
        }
        """;

    [Test]
    public void Parse_ReadsLossRulesSalvageRulesAndLootTables()
    {
        var file = DebriefFile.Parse(File());

        file.Errors.Should().BeEmpty();
        var rules = file.Rules!;
        rules.Losses.Should().Be(new LossRules(0.3, 0.1, 0.15, 0.5, 0.6));
        rules.Salvage.PiecesFor("mech-guid").Should().Be(4);
        rules.Salvage.PiecesFor("car-guid").Should().Be(3);
        rules.Salvage.WreckPieces.Should().Be(2);
        rules.Loot.Has("hound").Should().BeTrue();
        rules.Loot.Tables["Hound"].Should().Equal(
            new LootEntry(new Salvage(SalvageKind.Item, "gun-guid"), 2),
            new LootEntry(new Salvage(SalvageKind.ChassisPiece, "mech-guid"), 1),
            new LootEntry(null, 1));
    }

    [TestCase("""{ "item": "gun-guid", "chassisPiece": "mech-guid", "weight": 1 }""", "both")]
    [TestCase("""{ "item": "gun-guid", "weight": 0 }""", "weight")]
    [TestCase("""{ "item": "item:gun-long", "weight": 1 }""", "lootTables 'Hound' entry 0: 'item:gun-long' is an item variant")]
    public void Parse_RejectsBadLootEntries(string entry, string error)
    {
        var file = DebriefFile.Parse(File(entry));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [TestCase(", \"wreckPieces\": 2", "", "wreckPieces is missing")]
    [TestCase(", \"wreckPieces\": 2", ", \"wreckPieces\": -1", "wreckPieces must be at least 0")]
    public void Parse_RejectsAMissingOrNegativeWreckPieces(string field, string replacement, string error)
    {
        var file = DebriefFile.Parse(File().Replace(field, replacement));

        file.Rules.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(error);
    }

    [Test]
    public void Parse_RejectsAnItemVariantAsTheContractReward() =>
        DebriefFile.Parse(File().Replace("[ { \"weight\": 1 } ]", "[ { \"item\": \"item:gun-long\", \"weight\": 1 } ]"))
            .Errors.Should().Equal("salvage.contractReward entry 0: 'item:gun-long' is an item variant; loot can't name item variants");

    [Test]
    public void Parse_RejectsMissingSections() =>
        DebriefFile.Parse("""{ "schemaVersion": 1 }""").Errors.Should().ContainSingle().Which.Should().Contain("losses is missing");

    [Test]
    public void WithoutItems_TakesTheEntriesThatDropAnExcludedItemOutOfTheTablesAndTheReward()
    {
        var rules = DebriefFile.Parse(File()).Rules!;
        var reward = new LootEntry(new Salvage(SalvageKind.Item, "mortar-guid"), 1);
        rules = rules with { Salvage = rules.Salvage with { ContractReward = [reward, new LootEntry(null, 1)] } };

        var narrowed = rules.WithoutItems(item => item is "gun-guid" or "mortar-guid");

        narrowed.Loot.Tables["Hound"].Select(entry => entry.Drop?.Id).Should().Equal("mech-guid", null);
        narrowed.Salvage.ContractReward.Should().ContainSingle().Which.Drop.Should().BeNull();
        narrowed.Salvage.PiecesFor("mech-guid").Should().Be(4);
    }

    [Test]
    public void LootTables_RollByWeight()
    {
        var tables = DebriefFile.Parse(File()).Rules!.Loot;
        var random = new SeededRandom(7);
        var drops = new System.Collections.Generic.Dictionary<string, int>();
        for (var i = 0; i < 400; i++)
        {
            var key = tables.Roll("Hound", random)?.Kind.ToString() ?? "nothing";
            drops[key] = drops.TryGetValue(key, out var n) ? n + 1 : 1;
        }

        drops["Item"].Should().BeInRange(160, 240);
        drops["ChassisPiece"].Should().BeInRange(70, 130);
        drops["nothing"].Should().BeInRange(70, 130);
        tables.Roll("Unknown", random).Should().BeNull();
    }

    [Test]
    public void ShippedFile_IsValid() => Shipped().Errors.Should().BeEmpty();

    [TestCase("CR-EX-34 Scavenger")]
    [TestCase("CR-RK-34 Scavenger-RK")]
    [TestCase("CR-RK-34 Scavenger")]
    public void ShippedFile_GivesEveryScavengerSalvageAtTheSameOdds(string core)
    {
        var rules = Shipped().Rules!;

        rules.Loot.Tables.Should().ContainKey(core);
        rules.Loot.Tables[core].Select(entry => (entry.Drop?.Kind, entry.Weight)).Should()
            .Equal((SalvageKind.Item, 1), (SalvageKind.Item, 2), (SalvageKind.ChassisPiece, 1), (SalvageKind.Item, 1), (null, 4));
        Enumerable.Range(0, 50).SelectMany(seed => new CoreKill(core).RollSalvage(rules, new SeededRandom(seed))).Should().NotBeEmpty();
    }

    [TestCase("35837dfa-6996-44d2-bfc7-97827df2e16a", "MX-SP-24 Bastion")] // Breaker
    [TestCase("5c159e6a-3865-40e7-bae5-117c7993866b", "CR-RK-21 Auger-RK")] // Needle Swarm
    [TestCase("f26f0661-d525-4ddc-9d67-8f340498676c", "CR-EX-34 Scavenger")] // Rail Lance
    [TestCase("f3738337-19b2-49de-b6c2-b389fc9c6f12", "CR-RK-34 Scavenger-RK")] // Bombard
    [TestCase("a07f520a-6243-4c40-8f9e-2d49424fc703", "CR-RK-34 Scavenger")] // Sandblaster
    [TestCase("e2176bc1-37c9-4681-b3f6-a71fb782a27a", "Enforcer")] // Compact Shield
    [TestCase("529558b6-2c4f-4ec2-871d-7acf85dc2453", "Armed Response")] // Shield Generator
    public void ShippedFile_DropsAHighValueItemFromOneHeavyHiveUnitAtWeightOne(string item, string core)
    {
        var tables = Shipped().Rules!.Loot.Tables;

        tables.Where(table => table.Value.Any(entry => entry.Drop?.Id == item)).Select(table => table.Key).Should().Equal(core);
        tables[core].Where(entry => entry.Drop?.Id == item).Select(entry => entry.Weight).Should().Equal(1);
    }

    [Test]
    public void KillOf_IsTheNamedUnitsKill_AndNullForAnyOther()
    {
        var rules = DebriefFile.Parse(WithUnits("""{ "E_Walker": "Walker" }""")).Rules!;

        rules.KillOf("E_Walker").Should().Be(new CoreKill("Walker"));
        rules.KillOf("E_Tank").Should().BeNull();
        DebriefFile.Parse(File()).Rules!.KillOf("E_Walker").Should().BeNull();
    }

    [Test]
    public void Parse_RejectsAUnitWithoutAName() =>
        DebriefFile.Parse(WithUnits("""{ "E_Walker": " " }""")).Errors.Should().Equal("corelessUnits 'E_Walker' has no name");

    [Test]
    public void ShippedFile_GivesTheDemoUnitAKillWithSalvage()
    {
        var rules = Shipped().Rules!;

        var kill = rules.KillOf("E_DemolitionWorker")!;

        kill.Name.Should().Be("DEMO Unit");
        Enumerable.Range(0, 50).SelectMany(seed => kill.RollSalvage(rules, new SeededRandom(seed))).Should().NotBeEmpty();
    }

    private static string WithUnits(string units) => File().Replace("\"lootTables\"", $"\"corelessUnits\": {units}, \"lootTables\"");

    private static DebriefFile Shipped() =>
        DebriefFile.Parse(System.IO.File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "debrief.json")));
}
