using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Bases;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Contracts;

namespace MercHavoc.Tests.Bases;

public class FireMissionTests
{
    private const string Winch = "\"upkeep\": 5";

    [Test]
    public void Parse_ReadsAStrikeWithNumbersOfItsOwn()
    {
        var file = BaseFile.Parse(BaseFixtures.File.Replace(Winch, """
            "upkeep": 5, "effects": [ { "kind": "fireMission", "item": "a" },
              { "kind": "fireMission", "item": "b", "shells": 40, "circle": 28, "seconds": 4.5, "damage": 50, "blast": 5, "rocket": "c" } ]
            """));

        file.Errors.Should().BeEmpty();
        file.Catalog!.Section("artillery")!.Entry("winch")!.Effects.Should()
            .Equal(new FireMissionEffect("a"), new FireMissionEffect("b", 40, 28, 4.5, 50, 5, "c"));
    }

    [TestCase("", "has no item")]
    [TestCase("\"item\": \"a\", \"shells\": 0", "shells must be from 1 to 256")]
    [TestCase("\"item\": \"a\", \"circle\": 65", "circle must be from 1 to 64")]
    [TestCase("\"item\": \"a\", \"seconds\": -1", "seconds can't be negative")]
    [TestCase("\"item\": \"a\", \"damage\": 0", "damage must be at least 1")]
    [TestCase("\"item\": \"a\", \"blast\": 0", "blast must be above 0")]
    public void Parse_ReportsWhatIsWrongWithAStrike(string fields, string error) =>
        BaseFile.Parse(BaseFixtures.File.Replace(Winch, $"\"upkeep\": 5, \"effects\": [ {{ \"kind\": \"fireMission\"{(fields == "" ? "" : ", ")}{fields} }} ]"))
            .Errors.Should().ContainSingle().Which.Should().Contain($"entry 'winch', effect 1: {error}");

    [Test]
    public void Describe_NamesTheShellsWhereContentDoes()
    {
        new FireMissionEffect("a").Describe().Should().Be("1 strike per contract");
        new FireMissionEffect("a", 32, Damage: 100).Describe().Should().Be("1 strike per contract: 32 shells, 100 damage each");
        new FireMissionEffect("a", 40, Rocket: "c").Describe().Should().Be("1 strike per contract: 40 rockets");
    }

    [Test]
    public void ShippedArtillery_IsToldApartByItsText()
    {
        var file = BaseFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "base.json")));

        file.Catalog!.Section("artillery")!.Entries.Select(module => module.Effects.Single().Describe()).Should().OnlyHaveUniqueItems();
    }

    [Test]
    public void ShippedArtillery_GivesAContractItsStrike_AndADuelNone()
    {
        var file = BaseFile.Parse(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "base.json")));
        var outfitBase = new OutfitBase(file.Catalog!);
        var contract = ContractFixtures.Contract();
        FireMissions.For(outfitBase, contract).Should().BeEmpty();

        foreach (var module in file.Catalog!.Section("artillery")!.Entries)
        {
            outfitBase.Fit("artillery", module.Id);

            FireMissions.For(outfitBase, contract).Should().Equal(new FireMission(module.Label, (FireMissionEffect)module.Effects.Single()));
            FireMissions.For(outfitBase, contract with { Type = ContractTemplate.DuelType }).Should().BeEmpty();
        }
    }
}
