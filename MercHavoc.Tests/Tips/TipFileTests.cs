using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Debriefs;
using MercHavoc.Core.Economy;
using MercHavoc.Core.Tips;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Pilots;

namespace MercHavoc.Tests.Tips;

public class TipFileTests
{
    // The tip panel holds five lines of about 55 characters at 16:9 and 4:3; this leaves one free.
    private const int LongestText = 200;

    private static readonly IReadOnlyDictionary<string, string?> Numbers = new Dictionary<string, string?> { ["refitDays"] = "2 days" };

    [Test]
    public void Parse_ReadsTexts_FilledFromTheNumbers_AndTheGamesTips()
    {
        var file = Parse("""
            "A refit takes {refitDays}.",
            { "text": "Raiders come close.", "when": { "target": "industrial", "difficulty": { "min": 3 } }, "weight": 4 },
            { "game": "Tip_Plasma" }
            """);

        file.Errors.Should().BeEmpty();
        file.Tips.Select(tip => (tip.Text, tip.GameTip, tip.When.Count, tip.Weight)).Should().Equal(
            ("A refit takes 2 days.", null, 0, 1), ("Raiders come close.", null, 2, 4), (null, "Tip_Plasma", 0, 1));
    }

    [TestCase("{}", "either text or game")]
    [TestCase("""{ "text": "A", "game": "B" }""", "either text or game")]
    [TestCase("""{ "text": "A", "weight": 0 }""", "weight")]
    [TestCase("""{ "text": "A", "when": { "target": "nobody" } }""", "nobody")]
    [TestCase("""{ "text": "A", "colour": "red" }""", "colour")]
    [TestCase("\"Costs {scrip}.\"", "{scrip}")]
    [TestCase("\"{target:Is|Are} close.\"", "{target:Is|Are}")]
    [TestCase("\"Costs {refitDays.\"", "brace")]
    [TestCase("7", "a text or an object")]
    public void Parse_LeavesOutATipWithAProblem(string tip, string problem)
    {
        var file = Parse($"\"Fine.\",\n{tip}");

        file.Tips.Should().ContainSingle().Which.Text.Should().Be("Fine.");
        file.Errors.Should().ContainSingle().Which.Should().StartWith("line 2: ").And.Contain(problem);
    }

    [TestCase("{ nope", "Invalid")]
    [TestCase("""{ "schemaVersion": 2, "tips": [ "A" ] }""", "schemaVersion")]
    [TestCase("""{ "schemaVersion": 1, "tips": [] }""", "no tips")]
    public void Parse_ReportsAFileThatCantBeRead(string json, string problem)
    {
        var file = TipFile.Parse(json, ContractFixtures.Content(), Numbers);

        file.Tips.Should().BeEmpty();
        file.Errors.Should().ContainSingle().Which.Should().Contain(problem);
    }

    [Test]
    public void ShippedTips_AreValid_Unique_AndFitTheLoadingScreen()
    {
        var file = TipFile.Parse(Content("tips.json"), ContractFixtures.Shipped().Content!, ShippedNumbers());

        file.Errors.Should().BeEmpty();
        var texts = file.Tips.Select(tip => tip.Text).OfType<string>().ToList();
        texts.Should().OnlyHaveUniqueItems().And.OnlyContain(text => text.Length <= LongestText);
        file.Tips.Count(tip => tip.When.Count == 0).Should().BeGreaterThan(20, "a load without a contract has enough tips to draw from");
    }

    private static IReadOnlyDictionary<string, string?> ShippedNumbers()
    {
        var economy = EconomyFile.Parse(Content("economy.json"));
        return TipNumbers.Of(economy.Refit, DebriefFile.Parse(Content("debrief.json")).Rules, PilotFixtures.Book.Rules, ContractFixtures.Shipped().Content!.Board);
    }

    private static string Content(string name) => File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", name));

    private static TipFile Parse(string tips) =>
        TipFile.Parse($"{{ \"schemaVersion\": 1, \"tips\": [ {tips} ] }}", ContractFixtures.Content(), Numbers);
}
