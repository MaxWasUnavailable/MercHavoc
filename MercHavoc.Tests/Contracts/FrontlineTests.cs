using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Worlds;

namespace MercHavoc.Tests.Contracts;

/// <summary>Frontline contracts: their allies in the content, on the board and in a contract.</summary>
public class FrontlineTests
{
    private const string Allies = "\"allies\": { \"share\": 0.5, \"count\": [2, 4], \"way\": [\"assembly\", \"gate\", \"yard\"] },";

    private const string Templates = """
        [
          {
            "id": "push", "name": "Push", "mission": "SD_CompoundCombat", "map": "Dune Compound", "type": "frontline", "recipe": "marks",
            "native": "hive-industrial", "employers": ["militia", "uee", "coalition"], "targets": ["hive-industrial", "coalition", "militia", "uee"],
            "points": [ { "name": "assembly", "x": 60, "y": 60 }, { "name": "gate", "x": 200, "y": 60 }, { "name": "yard", "x": 260, "y": 60 } ],
            "allies": { "share": 0.5, "count": [2, 4], "way": ["assembly", "gate", "yard"] },
            "objectives": [
              { "id": "garrison", "kind": "destroy", "label": "Destroy the Garrison", "required": true },
              { "id": "through", "kind": "allies", "label": "Bring the Allies Through", "required": false },
              { "id": "yard", "kind": "reach", "label": "Hold the Yard", "required": true, "place": "point:yard", "seconds": 60, "clear": true, "stage": 2 }
            ],
            "difficulty": { "min": 2, "max": 8 }, "days": 3, "basePay": 5500
          },
          {
            "id": "strike", "name": "Strike", "mission": "SD_CompoundCombat", "map": "Dune Compound", "type": "strike",
            "native": "hive-industrial", "employers": ["militia", "uee", "coalition"], "targets": ["hive-industrial"],
            "objectives": [ { "id": "Obj_CompoundCombat_Elimination", "label": "Elimination", "required": true } ],
            "difficulty": { "min": 1, "max": 8 }, "days": 3, "basePay": 5500
          }
        ]
        """;

    private static readonly World Shipped = WorldFixtures.Shipped();

    private static readonly BoardRules Rules = new([new BoardRing(3, 1), new BoardRing(2)], 7) { Frontline = new BoardFrontline(2, 5) };

    [Test]
    public void Parse_ReadsTheAllies()
    {
        var file = ContractFixtures.OnShippedMaps(Templates);

        file.Errors.Should().BeEmpty();
        file.Content!.Template("push")!.Allies.Should().BeEquivalentTo(new AllyTerms(0.5, new IntRange(2, 4), ["assembly", "gate", "yard"]));
    }

    [TestCase(Allies, "", "a frontline contract needs allies")]
    [TestCase("\"type\": \"frontline\"", "\"type\": \"strike\"", "only a frontline contract has allies")]
    [TestCase("\"share\": 0.5", "\"share\": 0", "share must be above 0")]
    [TestCase("[2, 4]", "[3, 5]", "count must be the fewest and the most")]
    [TestCase("[2, 4]", "[2]", "count must be the fewest and the most")]
    [TestCase("\"gate\", \"yard\"]", "\"gate\", \"yard\", \"assembly\"]", "way must be 1 to 3 points")]
    [TestCase("\"gate\", \"yard\"]", "\"door\", \"yard\"]", "there is no point 'door'")]
    [TestCase("\"employers\": [\"militia\", \"uee\", \"coalition\"], \"targets\": [\"hive-industrial\", ", "\"employers\": [\"hive-broker\"], \"targets\": [\"hive-industrial\", ",
        "employer 'hive-broker' has no vehicles of its own to send")]
    [TestCase("\"label\": \"Bring the Allies Through\", \"required\": false", "\"label\": \"Bring the Allies Through\", \"required\": true", "allies can only be a bonus objective")]
    public void Parse_ReportsBadAllies(string from, string to, string error) =>
        ContractFixtures.OnShippedMaps(Templates.Replace(from, to)).Errors.Should().Contain(e => e.Contains("template 'push'") && e.Contains(error));

    [Test]
    public void Generate_FieldsAlliesOfTheEmployerAndCountsHalfOfThem([Values(2, 5, 8)] int ceiling)
    {
        var budget = ContractGeneratorTests.Shipped().Recipes.Budget;

        var pushes = Boards(Fought("militia", "coalition"), ceiling).SelectMany(b => b).Where(c => c.Type == ContractTemplate.FrontlineType).ToList();

        foreach (var contract in pushes)
        {
            var units = Content().Faction(contract.EmployerId)!.Units;
            var allies = contract.Allies!.Variants;
            allies.Should().HaveCountGreaterThanOrEqualTo(2).And.HaveCountLessThanOrEqualTo(4);
            allies.Sum(v => units.Where(u => u.Variant == v).Min(u => u.Threat)).Should().BeLessThanOrEqualTo(budget.At(contract.Difficulty) / 2);
            var lost = contract.Objectives.Single(o => o.Id == "through").Spec!.Losses;
            (2 * (allies.Count - lost + 1)).Should().BeGreaterThanOrEqualTo(allies.Count);
            (2 * (allies.Count - lost)).Should().BeLessThan(allies.Count);
        }

        pushes.Select(c => c.Allies!.Variants.Count).Distinct().Should().HaveCountGreaterThan(1);
    }

    [Test]
    public void GenerateBoard_PostsOneFrontlineContractBetweenTheTwoSidesOfAContestedSector()
    {
        foreach (var board in Boards(Fought("militia", "hive"), 5))
        {
            var push = board.Single(c => c.Type == ContractTemplate.FrontlineType);
            (push.EmployerId, push.TargetId).Should().Be(("militia", "hive-industrial"), "HIVE hires nobody");
            board.ToList().IndexOf(push).Should().BeLessThan(2, "it takes a place of the first ring and leaves the easy one");
            board.Should().HaveCount(Rules.Size);
        }
    }

    [Test]
    public void GenerateBoard_PostsNoFrontlineContract_WhereNobodyFightsOrTooFarAway()
    {
        var quiet = new SectorState(Shipped.Sector("open-dunes")!, Shipped.Holder("militia")!, null);

        Boards(quiet, 5).Concat(Boards(Fought("militia", "hive"), 5, days: 6)).SelectMany(b => b).Should().OnlyContain(c => c.TemplateId == "strike");
    }

    [Test]
    public void FarthestIn_IsThePointOfTheStage()
    {
        var allies = new ContractAllies(["a", "b"], ["assembly", "gate", "yard"]);

        new[] { 1, 2, 3 }.Select(allies.FarthestIn).Should().Equal(1, 2, 2);
        (allies with { Way = ["yard"] }).FarthestIn(1).Should().Be(0);
    }

    private static SectorState Fought(string holder, string attacker) =>
        new(Shipped.Sector("open-dunes")!, Shipped.Holder(holder)!, new SectorContest(Shipped.Holder(attacker)!, 5));

    private static ContractContent Content() => ContractFixtures.OnShippedMaps(Templates).Content!;

    private static List<IReadOnlyList<Contract>> Boards(SectorState state, int ceiling, int days = 1)
    {
        var content = Content();
        var generator = new ContractGenerator(content, content.Templates, null, ContractGeneratorTests.Shipped().Recipes);
        var notoriety = Enumerable.Range(0, 101).First(n => ContractGeneratorTests.ShippedReputation(n, 0).Ceiling >= ceiling);
        return Enumerable.Range(0, 40)
            .Select(seed => generator.GenerateBoard(seed, Rules, ContractGeneratorTests.ShippedReputation(notoriety, 0), _ => days, _ => state)).ToList();
    }
}
