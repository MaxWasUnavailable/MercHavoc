using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Worlds;
using Newtonsoft.Json.Linq;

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

    private static readonly SectorState Quiet = new(Shipped.Sector("canyons")!, Shipped.Holder("militia")!, null);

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
    public void GenerateBoard_PostsOneFrontlineContractPerSector_ForTheNearestUpToTheRulesOffers()
    {
        var push = JArray.Parse(Templates)[0];
        var all = new JArray(JArray.Parse(Templates)[1]);
        var places = new Dictionary<string, (string Sector, int Days)>
        {
            ["far"] = ("open-dunes", 4), ["near-a"] = ("canyons", 1), ["near-b"] = ("canyons", 1), ["middle"] = ("outskirts", 3), ["strike"] = ("canyons", 1)
        };
        foreach (var id in places.Keys.Where(id => id != "strike"))
        {
            var copy = push.DeepClone();
            copy["id"] = id;
            all.Add(copy);
        }

        var content = ContractFixtures.OnShippedMaps(all.ToString()).Content!;
        var generator = new ContractGenerator(content, content.Templates, null, ContractGeneratorTests.Shipped().Recipes);
        var rules = new BoardRules([new BoardRing(3, 1), new BoardRing(2, 3), new BoardRing(2)], 7) { Frontline = new BoardFrontline(2, 5) };

        foreach (var seed in Enumerable.Range(0, 20))
        {
            var board = generator.GenerateBoard(seed, rules, ContractGeneratorTests.ShippedReputation(100, 0), t => places[t.Id].Days,
                t => Fought("militia", "coalition", places[t.Id].Sector));

            board.Where(c => c.Type == ContractTemplate.FrontlineType).Select(c => places[c.TemplateId].Sector).Should().BeEquivalentTo("canyons", "outskirts");
        }
    }

    [Test]
    public void GenerateBoard_PostsNoFrontlineContractInTheEasySlot()
    {
        var rules = Rules with { Rings = [new BoardRing(1, 1), new BoardRing(2)] };
        var content = Content();
        var generator = new ContractGenerator(content, content.Templates, null, ContractGeneratorTests.Shipped().Recipes);

        var board = generator.GenerateBoard(1, rules, ContractGeneratorTests.ShippedReputation(100, 0), _ => 1, _ => Fought("militia", "coalition"));

        board.Should().OnlyContain(c => c.TemplateId == "strike");
    }

    [Test]
    public void GenerateBoard_PaysAFrontlineContractTheFrontlineFactor()
    {
        var reputation = ContractGeneratorTests.ShippedReputation(100, 0);
        var content = Content();

        var push = Boards(Fought("militia", "coalition"), 5).SelectMany(b => b).First(c => c.Type == ContractTemplate.FrontlineType);

        var bonus = content.Pay.BonusPerObjective * content.Faction(push.EmployerId)!.Employment!.PayMultiplier *
                    reputation.BandWith(push.EmployerId).Pay * content.Pay.FrontlineFactor;
        push.BonusPerObjective.Should().BeCloseTo((int)bonus, (uint)content.Pay.RoundTo / 2);
    }

    [TestCase("militia", "hive")]
    [TestCase("hive", "coalition")]
    [TestCase("uee", "coalition")]
    [TestCase("coalition", "militia")]
    [TestCase("uee", "hive")]
    public void ShippedContent_PostsAttackAndDefenceForEitherSideOfTheOpenDunes(string holder, string attacker)
    {
        var generator = ContractGeneratorTests.Shipped().Generator;
        var state = Fought(holder, attacker);

        var pushes = Enumerable.Range(0, 60)
            .SelectMany(seed => generator.GenerateBoard(seed, Rules, ContractGeneratorTests.ShippedReputation(27, 0), _ => 1, t => t.Map == "Dune Compound" ? state : Quiet))
            .Where(c => c.Type == ContractTemplate.FrontlineType).ToList();

        pushes.Select(c => c.TemplateId).Distinct().Should().BeEquivalentTo("compound-push", "compound-garrison");
        pushes.Should().OnlyContain(c => c.Allies!.Variants.Count >= 3 && c.Force != null && c.Twist == null);
        pushes.Select(c => c.EmployerId).Distinct().Should().BeEquivalentTo(new[] { holder, attacker }.Where(side => side != "hive"));
    }

    [TestCase("between-the-walls", "fortress-pass")]
    [TestCase("daily-bread", "southern-district")]
    [TestCase("winter-coats", "frozen-wastes")]
    [TestCase("up-the-lane", "far-shore")]
    public void ShippedContent_PostsTheSectorsFrontlineContractForEitherSide(string template, string sector)
    {
        var generator = ContractGeneratorTests.Shipped().Generator;

        foreach (var (holder, attacker) in new[] { ("militia", "hive"), ("hive", "coalition"), ("uee", "coalition"), ("coalition", "militia") })
        {
            var offers = Enumerable.Range(0, 30)
                .SelectMany(seed => generator.GenerateBoard(seed, Rules, ContractGeneratorTests.ShippedReputation(40, 0), _ => 1, t => t.Id == template ? Fought(holder, attacker, sector) : Quiet))
                .Where(c => c.Type == ContractTemplate.FrontlineType).ToList();

            offers.Should().NotBeEmpty($"{holder} and {attacker} fight there").And.OnlyContain(c => c.TemplateId == template && c.Allies!.Variants.Count >= 3 && c.Force != null);
            offers.Select(c => c.EmployerId).Distinct().Should().BeEquivalentTo(new[] { holder, attacker }.Where(side => side != "hive"));
        }
    }

    [Test]
    public void ShippedContent_FitsEveryFrontlineContractToAnyTwoSides()
    {
        var content = ContractGeneratorTests.Shipped().Contracts;

        foreach (var template in content.Templates.Where(t => t.Type == ContractTemplate.FrontlineType))
        {
            template.Employers.Should().BeEquivalentTo(["militia", "uee", "coalition"], template.Id);
            // HIVE Industrial doesn't fight on HIVE Haven's maps.
            string[] hive = template.Native == "hive-haven" ? ["hive-haven"] : ["hive-industrial", "hive-haven"];
            template.Targets.Should().BeEquivalentTo([.. hive, "militia", "uee", "coalition"], template.Id);
        }
    }

    [Test]
    public void Generate_SpendsTheRecipesBudgetFactor()
    {
        var shipped = ContractGeneratorTests.Shipped();
        var generator = new ForceGenerator(shipped.Recipes);
        var recipe = shipped.Recipes.Recipe("marks")!;
        var militia = shipped.Contracts.Faction("militia")!;
        double Threat(double factor) => Enumerable.Range(0, 50)
            .Average(seed => generator.Generate(recipe with { BudgetFactor = factor }, militia, 5, new SeededRandom(seed))!.Origin!.StartThreat);

        Threat(1.3).Should().BeGreaterThan(Threat(1) * 1.15);
    }

    [Test]
    public void Generate_ScalesTheRecipesBudgetByTheForceSizeOfTheEnemyAndNotTheAllies()
    {
        var shipped = ContractGeneratorTests.Shipped();
        var generator = new ForceGenerator(shipped.Recipes);
        var recipe = shipped.Recipes.Recipe("front-attack")!;
        var militia = shipped.Contracts.Faction("militia")!;
        var larger = militia with { ForceSize = 1.5 };
        var terms = new AllyTerms(0.35, new IntRange(3, 4), ["yard"]);
        double Threat(Faction faction) => Enumerable.Range(0, 50)
            .Average(seed => generator.Generate(recipe, faction, 5, new SeededRandom(seed))!.Origin!.StartThreat);

        Threat(larger).Should().BeGreaterThan(Threat(militia) * 1.2);
        generator.Allies(terms, larger, 5, new SeededRandom(1)).Should().Equal(generator.Allies(terms, militia, 5, new SeededRandom(1)));
    }

    [Test]
    public void FarthestIn_IsThePointOfTheStage()
    {
        var allies = new ContractAllies(["a", "b"], ["assembly", "gate", "yard"]);

        new[] { 1, 2, 3 }.Select(allies.FarthestIn).Should().Equal(1, 2, 2);
        (allies with { Way = ["yard"] }).FarthestIn(1).Should().Be(0);
    }

    private static SectorState Fought(string holder, string attacker, string sector = "open-dunes") =>
        new(Shipped.Sector(sector)!,Shipped.Holder(holder)!, new SectorContest(Shipped.Holder(attacker)!, 5));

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
