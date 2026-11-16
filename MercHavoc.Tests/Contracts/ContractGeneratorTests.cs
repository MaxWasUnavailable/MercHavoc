using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ContractGeneratorTests
{
    private static readonly ContractContent Content = ContractFixtures.Content();

    [Test]
    public void Generate_IsDeterministicPerSeed()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        generator.Generate(42, 4).Should().BeEquivalentTo(generator.Generate(42, 4), o => o.WithStrictOrdering());
        generator.Generate(42, 4).Should().NotBeEquivalentTo(generator.Generate(43, 4));
    }

    [Test]
    public void Generate_FollowsTheTemplatesAndEmployers()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        contracts.Select(c => c.Id).Should().OnlyHaveUniqueItems();
        foreach (var contract in contracts)
        {
            var template = Content.Template(contract.TemplateId)!;
            var employer = Content.Employer(contract.EmployerId)!;
            template.Employers.Should().Contain(contract.EmployerId);
            employer.Targets.Should().Contain(contract.TargetId);
            template.Targets.Should().Contain(contract.TargetId);
            contract.Objectives.Count.Should().BeInRange(2, 3);
            contract.Objectives.Should().Contain(o => o.Required);
            var templateIds = template.Objectives.Select(o => o.Id).ToList();
            contract.Objectives.Select(o => templateIds.IndexOf(o.Id)).Should().NotContain(-1).And.BeInAscendingOrder();
            contract.Difficulty.Should().BeInRange(template.Difficulty.Min, template.Difficulty.Max);
            contract.Days.Should().Be(template.Days);
            contract.SalvageSharePercent.Should().BeInRange(10, 30);
            contract.Enemies.EnemyType.Should().Be(contract.TargetId == "haven" ? "EnemyTypeData_Haven" : null);
            if (template.TimeLimitMinutes is { } limit)
                contract.TimeLimitSeconds.Should().BeInRange(limit.Min * 60, limit.Max * 60);
            else
                contract.TimeLimitSeconds.Should().BeNull();
        }

        contracts.Select(c => c.EmployerId).Distinct().Should().HaveCount(2);
        contracts.Select(c => c.Objectives.Count).Distinct().Should().HaveCount(2);
    }

    [Test]
    public void Generate_KeepsTheBoardsOfTemplatesWithoutKinds()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        var board = generator.Generate(7, 4)
            .Select(c => $"{c.TemplateId} {c.EmployerId} {c.TargetId} {c.Difficulty} {string.Join("+", c.Objectives.Select(o => o.Id))} {c.Pay}");

        board.Should().Equal(
            "town-sweep militia industrial 2 Obj_Elimination+Obj_Cargo 4000",
            "town-sweep militia industrial 1 Obj_Elimination+Obj_Cargo 3000",
            "town-sweep militia industrial 1 Obj_Elimination+Obj_Cargo 3000",
            "gateway-raid broker haven 5 Obj_Radar+Obj_SAM+Obj_Turrets 13500");
    }

    [Test]
    public void Generate_AlwaysIncludesTheObjectivesTheGameModeAdds()
    {
        var content = ContractFile.Parse(ContractFixtures.WithObjectiveKinds).Content!;
        var generator = new ContractGenerator(content, [content.Template("hold-the-town")!]);

        var contracts = Enumerable.Range(0, 20).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        contracts.Should().AllSatisfy(c => c.Objectives.Where(o => o.Spec != null).Should().BeEquivalentTo(new[]
        {
            new ContractObjective("hold", "Hold out", true, ObjectiveSpec.Survive(180)),
            new ContractObjective("relay", "Reach the relay", false, ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.Sector, "North"), 40))
        }));
        contracts.Select(c => c.Objectives.Count).Distinct().Should().BeEquivalentTo([2, 3]);
    }

    [Test]
    public void Generate_FieldsAForceOfTheTargetsFactionWhereTheTemplateListsOne()
    {
        var generator = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content());

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        generator.Generate(42, 4).Should().BeEquivalentTo(generator.Generate(42, 4), o => o.WithStrictOrdering());
        contracts.Where(c => c.TemplateId == "town-sweep").Should().OnlyContain(c => c.Force == null);
        var raids = contracts.Where(c => c.TemplateId == "gateway-raid").ToList();
        raids.Where(c => c.TargetId == "haven").Should().NotBeEmpty().And.OnlyContain(c => c.Force!.Id == "haven-garrison");
        raids.Where(c => c.TargetId == "industrial").Select(c => c.Force!.Id).Distinct().Should().BeEquivalentTo("industrial-waves", "industrial-patrol");
    }

    [Test]
    public void Generate_LeavesTheRestOfTheBoardAsWithoutForces()
    {
        var withForces = new ContractGenerator(Content, Content.Templates, ForceFixtures.Content()).Generate(7, 4);
        var without = new ContractGenerator(Content, Content.Templates).Generate(7, 4);

        without.Should().OnlyContain(c => c.Force == null);
        withForces.Select(c => c with { Force = null }).Should().BeEquivalentTo(without, o => o.WithStrictOrdering());
    }

    [Test]
    public void Generate_ScalesPayAndEnemiesWithDifficultyAndEmployer()
    {
        var generator = new ContractGenerator(Content, Content.Templates);

        var contracts = Enumerable.Range(0, 50).SelectMany(seed => generator.Generate(seed, 4)).ToList();

        // Gateway raid: (4000 base + 1000 per difficulty) x the employer's 1.0 or 1.5, rounded to 50.
        var militia = contracts.First(c => c is { TemplateId: "gateway-raid", EmployerId: "militia", Difficulty: 3 });
        militia.Should().BeEquivalentTo(new { Pay = 7000, BonusPerObjective = 500, StandingGain = 3, StandingLoss = 2 });
        militia.Enemies.Should().BeEquivalentTo(new { SpawnModifier = 1.2, PointLimitModifier = 1.1 });
        contracts.First(c => c is { TemplateId: "gateway-raid", EmployerId: "broker", Difficulty: 3 })
            .Should().BeEquivalentTo(new { Pay = 10500, BonusPerObjective = 750 });
    }

    [Test]
    public void Generate_CarriesTheTemplatesSquadCap()
    {
        var content = ContractFile.Parse(ContractFixtures.WithDestroy).Content!;

        var contracts = new ContractGenerator(content, content.Templates).Generate(7, 12);

        contracts.Should().OnlyContain(c => c.MaxSquadmates == content.Template(c.TemplateId)!.MaxSquadmates)
            .And.Contain(c => c.MaxSquadmates == 1);
    }
}