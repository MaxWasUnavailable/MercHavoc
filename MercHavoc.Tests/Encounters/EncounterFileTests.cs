using System.IO;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Encounters;
using MercHavoc.Tests.Contracts;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Worlds;

namespace MercHavoc.Tests.Encounters;

public class EncounterFileTests
{
    // Two encounters, each on lines of its own; the tests break the second.
    private const string Json = """
        {
          "schemaVersion": 1,
          "flags": { "helped": "Helped somebody", "hurried": { "text": "Left in a hurry", "days": 20 } },
          "encounters": [
            { "id": "quiet-road", "title": "Quiet Road", "at": "travel", "text": ["Nothing."],
              "choices": [{ "text": "Go on", "outcomes": [{ "text": "So it does." }] }, { "text": "Stop", "outcomes": [{ "text": "Still nothing." }] }] },
            { "id": "stuck-truck", "title": "Stuck Truck", "with": "militia", "at": ["travel", "waiting"], "weight": 2,
              "when": { "contested": "yes", "standing": { "militia": { "min": -5 } }, "notFlags": "hurried" },
              "text": ["A truck is stuck in {sector}.", { "when": { "flags": ["helped"] }, "text": "{employer} trucks are stuck again." }],
              "choices": [
                { "text": "Pull it out",
                  "outcomes": [{ "text": "It comes loose.", "effects": [{ "kind": "days", "days": 1 }] }] },
                { "text": "Drive past", "when": { "scrip": { "min": 10 } }, "outcomes": [{ "text": "It honks." }] }
              ] }
          ]
        }
        """;

    private static EncounterFile Parse(params string[] files) =>
        EncounterFile.Parse(files.Select((text, i) => ($"{i}.json", text)), WorldFixtures.World(), ContractFixtures.Content());

    [Test]
    public void Parse_ReadsEncountersAndFlags()
    {
        var file = Parse(Json);

        file.Errors.Should().BeEmpty();
        file.Content.Encounters.Select(e => e.Id).Should().Equal("quiet-road", "stuck-truck");
        file.Content.Flags.Should().Equal(new EncounterFlag("helped", "Helped somebody", null), new EncounterFlag("hurried", "Left in a hurry", 20));
    }

    [TestCase("[\"helped\"]", "[\"robbed\"]", 9, "the flag 'robbed' isn't declared")]
    [TestCase("\"text\": \"Pull it out\",", "\"text\": \"Pull it out\", \"when\": { \"home\": \"no\" },", 10, "needs one without conditions")]
    [TestCase("\"kind\": \"days\", \"days\": 1", "\"kind\": \"luck\"", 12, "unknown effect 'luck'")]
    [TestCase("\"days\": 1", "\"days\": 3", 12, "days must be from 1 to 2")]
    [TestCase("\"days\": 1", "\"days\": 1, \"amount\": 5", 12, "days has no amount")]
    [TestCase("\"kind\": \"days\", \"days\": 1", "\"kind\": \"scrip\", \"amount\": -2001", 12, "amount must be from -2000 to 2000")]
    [TestCase("\"kind\": \"days\", \"days\": 1", "\"kind\": \"standing\", \"faction\": \"nobody\", \"change\": 2", 12, "there is no faction 'nobody'")]
    [TestCase("\"kind\": \"days\", \"days\": 1", "\"kind\": \"standing\", \"faction\": \"militia\", \"change\": 11", 12, "change must be from -10 to 10")]
    [TestCase("\"kind\": \"days\", \"days\": 1", "\"kind\": \"damage\", \"hull\": 0.6", 12, "hull must be above 0 and at most 0.5")]
    [TestCase("\"kind\": \"days\", \"days\": 1", "\"kind\": \"stock\", \"count\": 1", 12, "needs an item or a piece")]
    [TestCase("\"kind\": \"days\", \"days\": 1", "\"kind\": \"flag\", \"set\": \"robbed\"", 12, "the flag 'robbed' isn't declared")]
    [TestCase("\"kind\": \"days\", \"days\": 1 }", "\"kind\": \"days\", \"days\": 1 }, { \"kind\": \"days\", \"days\": 2 }", 12, "changes what another effect")]
    [TestCase("\"kind\": \"days\"", "\"kidn\": \"days\"", 7, "kidn")]
    [TestCase("\"A truck is stuck in {sector}.\"", "\"{employer} has a truck stuck.\"", 9, "needs a line without conditions")]
    [TestCase("\"contested\": \"yes\"", "\"contested\": \"maybe\"", 8, "there is no 'maybe'")]
    [TestCase("Pull it out", "Pull it out with everything the outfit has got", 11, "more than 40 letters")]
    [TestCase("\"id\": \"stuck-truck\"", "\"id\": \"quiet-road\"", 7, "is used by another encounter")]
    public void Parse_LeavesOutAnEncounterWithAnError_AndNamesItsLine(string from, string to, int line, string problem)
    {
        Json.Should().Contain(from);

        var file = Parse(Json.Replace(from, to));

        file.Content.Encounters.Select(e => e.Id).Should().Equal("quiet-road");
        file.Errors.Should().ContainSingle().Which.Should().StartWith($"0.json: line {line}: ").And.Contain(problem);
    }

    [Test]
    public void Parse_AFrontNeedsAContestedSector()
    {
        const string front = "\"kind\": \"front\", \"for\": \"holder\"";
        var contested = Json.Replace("\"kind\": \"days\", \"days\": 1", front);

        Parse(contested).Errors.Should().BeEmpty();
        Parse(contested.Replace("\"contested\": \"yes\", ", "")).Errors.Should().ContainSingle().Which.Should().Contain("contested: yes");
    }

    [Test]
    public void Parse_AFileThatIsntJson_LeavesTheOthers_AndFlagsCountInEveryFile()
    {
        const string flags = "{ \"schemaVersion\": 1, \"flags\": { \"robbed\": \"Robbed somebody\" } }";

        var file = Parse(Json.Replace("[\"helped\"]", "[\"robbed\"]"), "{ oops", flags);

        file.Content.Encounters.Should().HaveCount(2);
        file.Errors.Should().ContainSingle().Which.Should().StartWith("1.json: ");
    }

    [Test]
    public void Shipped_HasNoProblems_AndEveryFlagReadIsSetSomewhere()
    {
        var content = Shipped().Content;

        content.Encounters.Select(e => e.Id).Should().Contain(["trucks-on-the-road", "hauler-yard", "raider-toll"]);
        var conditions = content.Encounters.SelectMany(e => e.Text.Select(t => t.When).Concat(e.Choices.Select(c => c.When)).Append(e.When));
        var set = content.Encounters.SelectMany(e => e.Choices).SelectMany(c => c.Outcomes).SelectMany(o => o.Effects).OfType<FlagEffect>().Where(f => f.Set).Select(f => f.Flag);
        conditions.SelectMany(c => c.Flags.Concat(c.NotFlags)).Except(set).Should().BeEmpty();
    }

    internal static EncounterFile Shipped()
    {
        var file = EncounterFile.Parse(FactionFixtures.FilesIn(Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", "encounters")),
            WorldFixtures.Shipped(), ContractFixtures.Shipped().Content!);
        file.Errors.Should().BeEmpty();
        return file;
    }
}
