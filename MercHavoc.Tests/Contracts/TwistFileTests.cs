using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Forces;

namespace MercHavoc.Tests.Contracts;

public class TwistFileTests
{
    [Test]
    public void Parse_ReadsEveryChange()
    {
        var file = TwistFixtures.Parse();

        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        content.Chance.Should().Be(1);
        content.Twists.Select(t => (t.Id, t.Label, t.Weight, t.Pay, t.Change.IsTerm)).Should().Equal(
            ("clock", "Short clock", 2, 1.25, true), ("solo", "No squad", 1, 1.5, true), ("errand", "Side job", 1, 1, true),
            ("alarm", null, 1, 1.1, false), ("order", null, 1, 1, false));
        content.Twist("clock")!.Change.Should().Be(new TimeLimitTwist(new IntRange(6, 8)));
        content.Twist("clock")!.When.Should().BeEquivalentTo(new { Count = 2, Difficulty = new IntRange(2, 10) });
        content.Twist("solo")!.Change.Should().Be(new SquadTwist(0));
        ((ObjectiveTwist)content.Twist("errand")!.Change).Objective.Should().Be(
            new ObjectiveOption("errand", "Tag the {map} pump", false, ObjectiveSpec.Work(ForcePlacement.Sectors, 1, 5)));
        ((ReinforcementTwist)content.Twist("alarm")!.Change).Reinforcement.When.Kind.Should().Be(ForceTriggerKind.Contact);
        ((LastOrderTwist)content.Twist("order")!.Change).Objective.Should().BeEquivalentTo(new { Id = "order", Stage = 2, Notice = "{employer} {employer:wants|want} it." });
    }

    [TestCase("\"maxSquadmates\": 0", "\"maxSquadmates\": -1", "maxSquadmates can't be negative")]
    [TestCase("\"maxSquadmates\": 0", "\"maxSquadmates\": 0.5", "must be a whole number")]
    [TestCase("\"maxSquadmates\": 0", "\"maxSquadmates\": 0, \"timeLimitMinutes\": { \"min\": 5, \"max\": 6 }", "needs exactly one of")]
    [TestCase(", \"maxSquadmates\": 0", "", "needs exactly one of")]
    [TestCase("\"maxSquadmates\": 0", "\"maxSquadmates\": 0, \"weight\": 0", "weight must be at least 1")]
    [TestCase("\"pay\": 1.5", "\"pay\": 0", "pay must be positive")]
    [TestCase("\"pay\": 1.5", "\"pays\": 1.5", "pays")]
    [TestCase("\"label\": \"No squad\", ", "", "needs a label")]
    [TestCase("\"No squad\"", "\"No squad for {map}\"", "label takes no placeholders")]
    [TestCase("\"maxSquadmates\": 0", "\"maxSquadmates\": 0, \"when\": { \"type\": \"picnic\" }", "condition 'type': no contract has 'picnic'")]
    [TestCase("\"maxSquadmates\": 0", "\"maxSquadmates\": 0, \"except\": [\"town-picnic\"]", "except: there is no template 'town-picnic'")]
    [TestCase("\"maxSquadmates\": 0", "\"maxSquadmates\": 0, \"when\": { \"mood\": \"bad\" }", "unknown condition 'mood'")]
    public void Parse_LeavesOutOnlyATwistWithAProblem(string text, string broken, string problem)
    {
        var file = TwistFixtures.Parse(TwistFixtures.Json.Replace(text, broken));

        file.Errors.Should().ContainSingle().Which.Should().StartWith("line 6: twist 'solo': ").And.Contain(problem);
        file.Content!.Twists.Select(t => t.Id).Should().Equal("clock", "errand", "alarm", "order");
    }

    [TestCase("\"id\": \"errand\", \"kind\": \"work\"", "\"id\": \"errand\", \"kind\": \"survive\"", "kind must be reach, work or recover")]
    [TestCase("\"place\": \"sectors\", \"seconds\": 5", "\"place\": \"sector:North\", \"seconds\": 5", "names no sector")]
    [TestCase("\"place\": \"sectors\", \"seconds\": 5", "\"place\": \"site\", \"seconds\": 5", "names no sector or site")]
    [TestCase("\"when\": { \"contact\": true }", "\"when\": { \"contact\": true }, \"at\": \"site\"", "names no sector or site")]
    [TestCase("\"place\": \"sectors\", \"seconds\": 5", "\"place\": \"points\", \"seconds\": 5", "and no points")]
    [TestCase("\"when\": { \"contact\": true }", "\"when\": { \"contact\": true }, \"at\": \"point:gate\"", "and no points")]
    [TestCase("\"seconds\": 5", "\"seconds\": 5, \"required\": true", "is a bonus objective")]
    [TestCase("\"seconds\": 5", "\"seconds\": 5, \"stage\": 2", "takes no stage")]
    [TestCase("\"seconds\": 5", "\"seconds\": 5, \"notice\": \"Now.\"", "stage 1 takes none")]
    [TestCase("Tag the {map} pump", "Tag the {goods}", "unknown placeholder {goods}")]
    [TestCase("\"pattern\": \"patrol\", \"share\"", "\"pattern\": \"parade\", \"share\"", "unknown squad pattern 'parade'")]
    [TestCase("\"contact\": true }", "\"objectiveCompleted\": \"Obj_Radar\" }", "a recipe names objectives only")]
    [TestCase("\"order\": \"hunt\"", "\"order\": \"hunt\", \"tag\": \"late\"", "can't have a tag")]
    [TestCase("\"order\": \"hunt\"", "\"order\": \"hunt\", \"target\": true", "can't be a target")]
    [TestCase("\"order\": \"hunt\"", "\"order\": \"convoy\"", "can't be a convoy or an escort")]
    [TestCase("\"order\": \"hunt\"", "\"order\": \"escort\"", "can't be a convoy or an escort")]
    [TestCase("{ \"contact\": true }", "{ \"everySeconds\": 60 }, \"times\": \"forever\"", "can't be \"forever\"")]
    [TestCase("\"pay\": 1.1", "\"label\": \"Alarm\"", "takes no label")]
    [TestCase("\"pay\": 1.1", "\"id\": \"clock\"", "its id is used twice")]
    public void Parse_ChecksObjectivesAndReinforcements(string text, string broken, string problem)
    {
        var file = TwistFixtures.Parse(TwistFixtures.Json.Replace(text, broken));

        file.Errors.Should().Contain(e => e.Contains(problem));
        file.Content!.Twists.Should().HaveCount(4);
    }

    [Test]
    public void Parse_ReportsAReinforcementWhoseSquadHasTags()
    {
        var recipes = ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithColumn).Content;
        var json = TwistFixtures.Json.Replace("\"pattern\": \"patrol\"", "\"pattern\": [\"patrol\", \"freight\"]");

        TwistFile.Parse(json, ContractFixtures.Content(), recipes).Errors.Should().ContainSingle().Which.Should().EndWith("reinforcement: can't have a tag");
    }

    [TestCase("\"schemaVersion\": 1", "\"schemaVersion\": 2", "schemaVersion 2")]
    [TestCase("\"chance\": 1", "\"chance\": 1.2", "chance")]
    [TestCase("\"twists\": [", "\"twists\": ", "Invalid twist file")]
    [TestCase("\"chance\": 1,", "\"chance\": 1 }", "there are no twists")]
    public void Parse_FailsOnAFileThatCantBeRead(string text, string broken, string problem)
    {
        var file = TwistFixtures.Parse(TwistFixtures.Json.Replace(text, broken));

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain(problem);
    }
}
