using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Forces;
using MercHavoc.Core.Outfits;
using MercHavoc.Core.Reputations;
using MercHavoc.Tests.Forces;
using MercHavoc.Tests.Reputations;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class TwistTests
{
    private static readonly ContractContent Content = ContractFixtures.Content();

    [Test]
    public void Generate_ChangesNothingButTheTwistsTermAndThePay()
    {
        foreach (var (plain, contract) in Pairs("solo"))
        {
            contract.Twist.Should().Be(new ContractTwist("solo", "No squad"));
            contract.MaxSquadmates.Should().Be(0);
            contract.Pay.Should().BeCloseTo((int)(plain.Pay * 1.5), 50, "the factor is on the pay before it is rounded");
            (contract with { Twist = null, MaxSquadmates = null, Pay = plain.Pay }).Should().BeEquivalentTo(plain);
        }
    }

    [Test]
    public void Generate_ShortensTheTimeLimitWhereTheConditionsMatch()
    {
        var pairs = Pairs("clock");

        pairs.Where(p => p.Plain.Difficulty < 2).Should().NotBeEmpty().And.OnlyContain(p => p.Twisted.Twist == null);
        pairs.Where(p => p.Plain.Difficulty >= 2).Should().NotBeEmpty()
            .And.OnlyContain(p => p.Twisted.TimeLimitSeconds >= 360 && p.Twisted.TimeLimitSeconds <= 480 && p.Twisted.Twist!.Id == "clock");
    }

    [Test]
    public void Generate_AddsTheBonusObjectiveAndFillsItsTexts()
    {
        foreach (var (plain, contract) in Pairs("errand"))
        {
            contract.Objectives.Take(plain.Objectives.Count).Should().Equal(plain.Objectives);
            contract.Objectives.Last().Should().BeEquivalentTo(new { Id = "errand", Label = $"Tag the {contract.Map} pump", Required = false, Stage = 1, Hidden = false });
            contract.IsStaged.Should().BeFalse();
        }
    }

    [Test]
    public void Generate_AddsTheReinforcementOfTheTargetToTheForce()
    {
        foreach (var (plain, contract) in Pairs("alarm").Where(p => p.Plain.Force!.Origin != null))
        {
            var added = contract.Force!.Reinforcements.Should().HaveCount(plain.Force!.Reinforcements.Count + 1).And.Subject.Last();
            added.When.Kind.Should().Be(ForceTriggerKind.Contact);
            added.Notice.Should().Be($"{contract.TargetName} calls it in.");
            added.Spawn.Groups.Should().OnlyContain(g => Content.Faction(contract.TargetId)!.Units.Any(u => u.Group == g));
            contract.Twist.Should().Be(new ContractTwist("alarm", null));
        }
    }

    [Test]
    public void Generate_HidesALastOrderInAStageOfItsOwnWhereOneObjectiveIsRequired()
    {
        var pairs = Pairs("order");

        pairs.Where(p => p.Plain.Objectives.Count(o => o.Required) > 1).Should().NotBeEmpty().And.OnlyContain(p => p.Twisted.Twist == null);
        foreach (var (_, contract) in pairs.Where(p => p.Plain.Objectives.Count(o => o.Required) == 1))
        {
            contract.Objectives.Last().Should().BeEquivalentTo(new { Id = "order", Required = false, Stage = 2, Hidden = true, Notice = "Planetary Militia wants it." },
                o => o.Excluding(x => x.Notice));
            contract.Objectives.Last().Notice.Should().Be($"{contract.EmployerName} wants it.");
            contract.Objectives.SkipLast(1).Should().OnlyContain(o => o.Stage == 1 && !o.Hidden);
        }
    }

    [Test]
    public void BriefingText_HasNoBonusForAHiddenObjectiveAlone()
    {
        var hidden = new ContractObjective("order", "Pick up the box", false, null) { Stage = 2, Hidden = true };
        var contract = ContractFixtures.Contract() with { Objectives = [ContractFixtures.Contract().Objectives[0], hidden] };

        BriefingText.Values(contract, ContractFixtures.Content())["bonus"].Should().BeNull();
    }

    [Test]
    public void TimeLimit_IsNoneForAContractThatHoldsOutIsShorterAlreadyOrHasMuchToDo()
    {
        var twist = new TimeLimitTwist(new IntRange(6, 8));

        twist.Of(ContractFixtures.Contract(360), Draw()).Should().BeNull();
        twist.Of(With(ObjectiveSpec.Survive(180)), Draw()).Should().BeNull();
        twist.Of(With(ObjectiveSpec.Protecting(new ProtectTerms(1, Seconds: 200))), Draw()).Should().BeNull();
        twist.Of(ContractFixtures.Contract(900), Draw(required: 3)).Should().BeNull();
        twist.Of(ContractFixtures.Contract(900), Draw(required: 2))!.TimeLimitSeconds.Should().BeInRange(360, 480);
    }

    [Test]
    public void LastOrder_IsNoneForAStagedContract()
    {
        var twist = TwistFixtures.Only("order").Twists[0].Change;
        var contract = ContractFixtures.Contract();
        var staged = contract with { Objectives = [contract.Objectives[0], contract.Objectives[1] with { Stage = 2 }] };

        twist.Of(contract, Draw())!.IsStaged.Should().BeTrue();
        twist.Of(staged, Draw()).Should().BeNull();
    }

    [Test]
    public void Generate_LeavesOutTheTemplatesATwistExcepts()
    {
        var solo = TwistFixtures.Only("solo");
        var twists = solo with { Twists = [solo.Twists[0] with { Except = ["town-sweep"] }] };
        var generator = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content(), ForceRecipeFixtures.Content(), twists);

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        contracts.Where(c => c.Twist == null).Select(c => c.TemplateId).Distinct().Should().Equal("town-sweep");
        contracts.Where(c => c.Twist != null).Select(c => c.TemplateId).Distinct().Should().Equal("gateway-raid");
    }

    [Test]
    public void Squad_IsNoneForAContractWithAsLowACap()
    {
        new SquadTwist(1).Of(ContractFixtures.Contract() with { MaxSquadmates = 1 }, Draw()).Should().BeNull();
        new SquadTwist(1).Of(ContractFixtures.Contract() with { MaxSquadmates = 3 }, Draw())!.MaxSquadmates.Should().Be(1);
    }

    [TestCase(1, 2, false)]
    [TestCase(1, 3, true)]
    [TestCase(0, 1, false)]
    [TestCase(0, 2, true)]
    public void Squad_IsNoneWhereTheOutfitsLimitIsAsLow(int squadmates, int squadLimit, bool fits) =>
        (new SquadTwist(squadmates).Of(ContractFixtures.Contract(), Draw() with { SquadLimit = squadLimit }) != null).Should().Be(fits);

    [Test]
    public void Reinforcement_IsNoneWhereItCouldntBeMetOrHoldsUpTheContract()
    {
        var twist = (ReinforcementTwist)TwistFixtures.Only("alarm").Twists[0].Change;
        var fielded = new ForceReinforcement(ForceFixtures.Force().Reinforcements[0].Spawn, twist.Reinforcement.When, 1, 0, null);
        var contract = ContractFixtures.Contract() with { Force = ForceFixtures.Force() };

        twist.Of(contract, Draw(fielded))!.Force!.Reinforcements.Last().Should().Be(fielded);
        twist.Of(contract, Draw()).Should().BeNull("the target can't field it");
        twist.Of(contract with { Force = null }, Draw(fielded)).Should().BeNull();
        twist.Of(contract with { Force = contract.Force with { Start = [] } }, Draw(fielded)).Should().BeNull("no unit is there to be met");
        twist.Of(With(ObjectiveSpec.Protecting(new ProtectTerms(1, UntilCleared: true))) with { Force = contract.Force }, Draw(fielded)).Should().BeNull();
    }

    [Test]
    public void GenerateBoard_GivesDuelsAndTheEasyContractNone()
    {
        var content = ContractFixtures.Parse(ContractFixtures.WithDuels).Content!;
        var generator = new ContractGenerator(content, content.Templates, ForceFixtures.Content(), ForceRecipeFixtures.Parse(contracts: ContractFixtures.WithDuels).Content!,
            TwistFixtures.Only("errand"));

        var boards = Enumerable.Range(0, 100).Select(seed => generator.GenerateBoard(seed, 3, ReputationFixtures.Reputation(20))).ToList();

        boards.Should().OnlyContain(b => b[2].Twist == null);
        var others = boards.SelectMany(b => b.Take(2)).ToList();
        others.Where(c => c.Type == "duel").Should().NotBeEmpty().And.OnlyContain(c => c.Twist == null);
        others.Where(c => c.Type != "duel").Should().NotBeEmpty().And.OnlyContain(c => c.Twist != null);
    }

    [Test]
    public void ShippedTwists_AreOnAboutAThirdOfTheContractsAndLeaveTheBoardItsDraw()
    {
        var (contracts, forces, recipes, twists) = Shipped();
        var plain = new ContractGenerator(contracts, contracts.Templates, forces, recipes);
        var twisted = new ContractGenerator(contracts, contracts.Templates, forces, recipes, twists);
        var rules = ReputationFixtures.Shipped().Rules!;

        foreach (var notoriety in new[] { 0, 27, 86 })
        {
            var reputation = new Reputation(rules, notoriety, rules.Factions.ToDictionary(f => f.Id, _ => 0), CalendarDate.First);
            var pairs = Enumerable.Range(0, 400).SelectMany(seed => plain.GenerateBoard(seed, contracts.BoardSize, reputation)
                .Zip(twisted.GenerateBoard(seed, contracts.BoardSize, reputation))).ToList();

            pairs.Average(p => p.Second.Twist != null ? 1.0 : 0).Should().BeInRange(0.28, 0.4, $"of notoriety {notoriety}");
            pairs.Should().OnlyContain(p => p.First.TemplateId == p.Second.TemplateId && p.First.Stakes == p.Second.Stakes && p.First.Difficulty == p.Second.Difficulty
                                            && p.First.SalvageSharePercent == p.Second.SalvageSharePercent && p.First.BonusPerObjective == p.Second.BonusPerObjective);
        }
    }

    [TestCase(2, new[] { "no-squad" })]
    [TestCase(3, new[] { "no-squad", "small-squad" })]
    [TestCase(4, new[] { "no-squad", "small-squad" })]
    public void ShippedTwists_CapTheSquadOnlyBelowTheOutfitsLimit(int squadLimit, string[] squadTwists)
    {
        var contracts = ShippedBoards(squadLimit).SelectMany(b => b).ToList();

        var capped = contracts.Where(c => c.Twist?.Id is "no-squad" or "small-squad").ToList();
        capped.Select(c => c.Twist!.Id).Distinct().Should().BeEquivalentTo(squadTwists);
        capped.Should().OnlyContain(c => c.MaxSquadmates + 1 < squadLimit);
    }

    [Test]
    public void ShippedContent_PostsTheSameBoardsAtALimitOf4AsWithoutOne() =>
        ShippedBoards(4).Select(JsonConvert.SerializeObject).Should().Equal(ShippedBoards(int.MaxValue).Select(JsonConvert.SerializeObject));

    [Test]
    public void ShippedTwists_AreEachDrawnByEveryTypeTheyList()
    {
        var (contracts, forces, recipes, twists) = Shipped();

        foreach (var twist in twists.Twists)
        {
            var generator = new ContractGenerator(contracts, contracts.Templates, forces, recipes, new TwistContent(1, [twist]));
            var drawn = Enumerable.Range(0, 300).SelectMany(seed => generator.Generate(seed, contracts.BoardSize)).Where(c => c.Twist != null).ToList();

            drawn.Select(c => c.Type).Distinct().Should().BeEquivalentTo(
                twist.When.Values.TryGetValue("type", out var types) ? types : ContractTemplate.MissionTypes.Where(t => t != ContractTemplate.DuelType), twist.Id);
            drawn.Should().OnlyContain(c => c.Force == null || c.Force.IsFinite || c.Force.Ambient || c.Force.Origin!.Recipe == "endless-waves", twist.Id);
            drawn.Should().OnlyContain(c => !c.UnfieldedObjectives().Any(), twist.Id);
        }
    }

    [Test]
    public void ShippedTwists_AreEightWithIdsAndDirectionsOfNoTemplate()
    {
        var (contracts, _, _, twists) = Shipped();
        var objectives = twists.Twists.Select(t => t.Change switch { ObjectiveTwist o => o.Objective, LastOrderTwist o => o.Objective, _ => null }).OfType<ObjectiveOption>().ToList();

        twists.Twists.Should().HaveCount(8);
        objectives.SelectMany(o => new[] { o.Label, o.Spec!.DeliverLabel }).OfType<string>().Select(Item).Should().NotIntersectWith(
            contracts.Templates.SelectMany(t => t.Objectives).SelectMany(o => new[] { o.Label, o.Spec?.DeliverLabel }).OfType<string>().Select(Item));
        objectives.Select(o => o.Id).Should().NotIntersectWith(contracts.Templates.SelectMany(t => t.Objectives).Select(o => o.Id));
        twists.Twists.SelectMany(t => new[] { t.Label, (t.Change as ReinforcementTwist)?.Reinforcement.Notice })
            .Concat(objectives.SelectMany(o => new[] { o.Label, o.Notice, o.Spec!.DeliverLabel }))
            .OfType<string>().Should().NotContain(t => Regex.IsMatch(t, @"\b(north|south|east|west)", RegexOptions.IgnoreCase));
    }

    // Boards of the shipped content at three levels of notoriety.
    private static List<IReadOnlyList<Contract>> ShippedBoards(int squadLimit)
    {
        var (contracts, forces, recipes, twists) = Shipped();
        var generator = new ContractGenerator(contracts, contracts.Templates, forces, recipes, twists, squadLimit);
        var rules = ReputationFixtures.Shipped().Rules!;
        return (from notoriety in new[] { 0, 27, 86 }
            let reputation = new Reputation(rules, notoriety, rules.Factions.ToDictionary(f => f.Id, _ => 0), CalendarDate.First)
            from seed in Enumerable.Range(0, 300)
            select generator.GenerateBoard(seed, contracts.BoardSize, reputation)).ToList();
    }

    // What a label asks for: its last two words, as in "Pick up the map case".
    private static string Item(string label) => string.Join(" ", label.Replace(" out", "").Split(' ').TakeLast(2));

    // Contracts of the fixture templates without twists and with the twist alone.
    private static List<(Contract Plain, Contract Twisted)> Pairs(string twist)
    {
        var plain = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content(), ForceRecipeFixtures.Content());
        var twisted = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content(), ForceRecipeFixtures.Content(), TwistFixtures.Only(twist));
        return Enumerable.Range(0, 50).SelectMany(seed => plain.Generate(seed, 4).Zip(twisted.Generate(seed, 4))).ToList();
    }

    private static Contract With(ObjectiveSpec spec) =>
        ContractFixtures.Contract(900) with { Objectives = [new ContractObjective("hold", "Hold", true, spec)] };

    private static TwistDraw Draw(ForceReinforcement? fielded = null, int required = 1) => new(new SeededRandom(1),
        Content.Template("gateway-raid")! with { Objectives = Enumerable.Range(1, required).Select(n => new ObjectiveOption($"o{n}", "Destroy Radar", true)).ToList() },
        _ => fielded, 4);

    private static (ContractContent Contracts, ForceContent Forces, ForceRecipes Recipes, TwistContent Twists) Shipped()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var forces = ForceFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "forces.json")), contracts).Content!;
        var recipes = ForceRecipeFixtures.Shipped(contracts).Content!;
        var twists = TwistFixtures.Shipped(contracts, recipes);
        twists.Errors.Should().BeEmpty();
        return (contracts, forces, recipes, twists.Content!);
    }
}
