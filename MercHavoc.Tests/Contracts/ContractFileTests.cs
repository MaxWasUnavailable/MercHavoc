using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Comms;
using MercHavoc.Tests.Factions;
using MercHavoc.Tests.Forces;
using MercHavoc.Tests.Maps;
using MercHavoc.Tests.Worlds;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Contracts;

public class ContractFileTests
{
    [Test]
    public void Parse_ReadsTemplatesAgainstTheFactions()
    {
        var file = ContractFixtures.Parse(ContractFixtures.Json);

        file.Errors.Should().BeEmpty();
        var content = file.Content!;
        content.Board.Should().BeEquivalentTo(new { Rings = new[] { new BoardRing(4) }, RenewDays = 7 });
        content.Employers.Should().HaveCount(2);
        content.Faction("haven")!.EnemyType.Should().Be("EnemyTypeData_Haven");
        content.Faction("haven")!.Kind.Should().Be("hive");
        content.Employer("broker")!.Kind.Should().Be("broker");
        var template = content.Templates[0];
        template.Should().BeEquivalentTo(new
        {
            Id = "gateway-raid", Mission = "SD_DuneGateway", Native = "industrial", Days = 3,
            Difficulty = new IntRange(2, 5), TimeLimitMinutes = new IntRange(10, 15), BasePay = 4000
        });
        template.Objectives.Should().HaveCount(4);
        content.Templates[1].TimeLimitMinutes.Should().BeNull();
        content.Templates[1].Should().BeEquivalentTo(new { Type = "strike", Recipe = (string?)null });
    }

    [Test]
    public void Parse_ReportsBrokenReferences()
    {
        var json = ContractFixtures.Json
            .Replace("\"employers\": [\"militia\"]", "\"employers\": [\"guild\"]")
            .Replace("\"targets\": [\"industrial\"]", "\"targets\": [\"pirates\"]")
            .Replace("\"type\": \"strike\"", "\"type\": \"heist\"");

        var file = ContractFixtures.Parse(json);

        file.Content!.Template("town-sweep").Should().BeNull();
        file.Errors.Should().Contain(e => e.Contains("town-sweep") && e.Contains("guild"))
            .And.Contain(e => e.Contains("town-sweep") && e.Contains("pirates"))
            .And.Contain(e => e.Contains("town-sweep") && e.Contains("heist"));
    }

    [Test]
    public void Parse_RequiresAMissionType()
    {
        var json = ContractFixtures.Json.Replace("\"map\": \"Small Town\", \"type\": \"strike\",", "\"map\": \"Small Town\",");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().ContainSingle().Which.Should().Contain("town-sweep").And.Contain("needs a type");
    }

    [Test]
    public void Parse_RequiresAnEmployerHostileToATarget()
    {
        var json = ContractFixtures.Json.Replace("\"employers\": [\"militia\"]", "\"employers\": [\"broker\"]");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().ContainSingle().Which.Should().Contain("town-sweep").And.Contain("hostile");
    }

    [Test]
    public void Parse_RequiresARequiredObjective()
    {
        var json = ContractFixtures.Json.Replace(
            """{ "id": "Obj_Elimination", "label": "Elimination", "required": true },""", "");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().ContainSingle().Which.Should().Contain("town-sweep").And.Contain("required objective");
    }

    [Test]
    public void Parse_ReadsObjectiveKinds()
    {
        var file = ContractFixtures.Parse(ContractFixtures.WithObjectiveKinds);

        file.Errors.Should().BeEmpty();
        file.Content!.Template("hold-the-town")!.Objectives.Should().BeEquivalentTo(new[]
        {
            new ObjectiveOption("Obj_Elimination", "Elimination", false),
            new ObjectiveOption("hold", "Hold out", true, ObjectiveSpec.Survive(180)),
            new ObjectiveOption("relay", "Reach the relay", false, ObjectiveSpec.Reach(new ForcePlacement(ForcePlacementKind.Sector, "North"), 40))
        }, o => o.WithStrictOrdering());
    }

    [Test]
    public void Parse_ReportsObjectiveKindsWithBadParameters()
    {
        var json = ContractFixtures.WithObjectiveKinds
            .Replace("\"seconds\": 180", "\"seconds\": 0")
            .Replace("\"place\": \"sector:North\"", "\"place\": \"nearPlayer\"")
            .Replace("""{ "id": "Obj_Elimination", "label": "Elimination", "required": false }""",
                """{ "id": "Obj_Elimination", "label": "Elimination", "required": false, "radius": 5 }""")
            .Replace("""{ "id": "Obj_Cargo", "label": "Destroy Cargo", "required": false }""",
                """{ "id": "Obj_Cargo", "kind": "escort", "label": "Escort", "required": false }""");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().HaveCount(4)
            .And.Contain(e => e.Contains("'hold'") && e.Contains("seconds"))
            .And.Contain(e => e.Contains("'relay'") && e.Contains("nearPlayer"))
            .And.Contain(e => e.Contains("'Obj_Elimination'") && e.Contains("radius"))
            .And.Contain(e => e.Contains("'Obj_Cargo'") && e.Contains("escort"));
    }

    [Test]
    public void Parse_ReportsAnObjectivePlacedNearTheObjectives()
    {
        var file = ContractFixtures.Parse(ContractFixtures.WithObjectiveKinds.Replace("\"place\": \"sector:North\"", "\"place\": \"objectives\""));

        file.Errors.Should().ContainSingle().Which.Should().Contain("'relay'").And.Contain("objectives");
    }

    [Test]
    public void Parse_ReportsAKindWithoutLabelAndAPlaceAtASurviveObjective()
    {
        var json = ContractFixtures.WithObjectiveKinds
            .Replace("\"label\": \"Hold out\"", "\"label\": \"\"")
            .Replace("\"place\": \"sector:North\"", "\"place\": \"nearObjective:hold\"");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().HaveCount(2)
            .And.Contain(e => e.Contains("'hold'") && e.Contains("label"))
            .And.Contain(e => e.Contains("'relay'") && e.Contains("survive"));
    }

    private const string Relay = """{ "id": "relay", "kind": "reach", "label": "Reach the relay", "required": false, "place": "sector:North", "radius": 40 }""";

    [Test]
    public void Parse_ReadsProtectObjectives()
    {
        var json = ContractFixtures.WithObjectiveKinds.Replace(Relay, """
            { "id": "depots", "kind": "protect", "label": "Protect the depots", "required": false, "sites": 2, "place": "sector:North",
              "health": 400, "lose": "all", "until": 240, "turrets": { "min": 2, "max": 6 }, "artillery": { "min": 0, "max": 2 } },
            { "id": "radars", "kind": "protect", "label": "Protect the radars", "required": false, "structures": "Obj_Radar", "lose": 2, "turrets": 1 }
            """);

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().BeEmpty();
        file.Content!.Template("hold-the-town")!.Objectives.Skip(2).Select(o => o.Spec).Should().Equal(
            ObjectiveSpec.Protecting(new ProtectTerms(2, Health: 400, Losses: null, Seconds: 240, Turrets: new IntRange(2, 6), Artillery: new IntRange(0, 2)),
                new ForcePlacement(ForcePlacementKind.Sector, "North")),
            ObjectiveSpec.Protecting(new ProtectTerms(0, "Obj_Radar", Losses: 2, Turrets: new IntRange(1, 1))));
    }

    [Test]
    public void Parse_ReportsProtectObjectivesWithBadParameters()
    {
        var json = ContractFixtures.WithObjectiveKinds
            .Replace("\"seconds\": 180", "\"seconds\": 180, \"sites\": 1, \"turrets\": 2")
            .Replace(Relay, """
                { "id": "both", "kind": "protect", "label": "Protect", "required": true, "sites": 2, "structures": "Obj_Radar", "lose": 3, "until": 60,
                  "turrets": { "min": 4, "max": 2 } },
                { "id": "own", "kind": "protect", "label": "Protect", "required": true, "structures": "Obj_Elimination", "place": "sectors", "lose": "some",
                  "turrets": 9, "artillery": 5 }
                """);

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().HaveCount(11)
            .And.Contain(e => e.Contains("'own'") && e.Contains("artillery must be"))
            .And.Contain(e => e.Contains("'hold'") && e.Contains("sites"))
            .And.Contain(e => e.Contains("'hold'") && e.Contains("turrets"))
            .And.Contain(e => e.Contains("'both'") && e.Contains("either sites, structures or a unit"))
            .And.Contain(e => e.Contains("'both'") && e.Contains("lose 3"))
            .And.Contain(e => e.Contains("'both'") && e.Contains("turrets"))
            .And.Contain(e => e.Contains("'own'") && e.Contains("turrets"))
            .And.Contain(e => e.Contains("'own'") && e.Contains("'Obj_Elimination'"))
            .And.Contain(e => e.Contains("'own'") && e.Contains("place"))
            .And.Contain(e => e.Contains("'own'") && e.Contains("lose"))
            .And.Contain(e => e.Contains("'own'") && e.Contains("until"));
    }

    [Test]
    public void Parse_RequiresAForceForAProtectObjectiveUntilCleared()
    {
        var json = ContractFixtures.WithObjectiveKinds.Replace(Relay,
            """{ "id": "depots", "kind": "protect", "label": "Protect the depots", "required": false, "sites": 1, "until": "cleared" }""");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().ContainSingle().Which.Should().Contain("'depots'").And.Contain("forces");
        ContractFixtures.Parse(json.Replace("\"basePay\": 2500", "\"basePay\": 2500, \"forces\": [\"haven-garrison\"]")).Errors.Should().BeEmpty();
    }

    [Test]
    public void Parse_KeepsContractsWithinTheMostObjectives()
    {
        var json = ContractFixtures.WithObjectiveKinds
            .Replace("""{ "id": "Obj_Elimination", "label": "Elimination", "required": false }""",
                """{ "id": "Obj_Elimination", "label": "Elimination", "required": true }""")
            .Replace("\"label\": \"Hold out\", \"required\": true", "\"label\": \"Hold out\", \"required\": false")
            .Replace("\"radius\": 40 }", "\"radius\": 40 }, { \"id\": \"scout\", \"kind\": \"reach\", \"label\": \"Scout\", \"place\": \"waveArea\" }");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().ContainSingle().Which.Should().Contain("hold-the-town").And.Contain($"exceed {ContractFile.MaxObjectives}");
    }

    [Test]
    public void Parse_RequiresAnEnemyTypeForTargetsOtherThanTheNativeFaction()
    {
        var factions = FactionFixtures.Factions(json => json.Replace(", \"enemyType\": \"EnemyTypeData_Haven\"", ""));

        var file = ContractFixtures.Parse(ContractFixtures.Json, factions);

        file.Errors.Should().Contain(e => e.Contains("gateway-raid") && e.Contains("haven") && e.Contains("enemyType"));
    }

    [Test]
    public void Parse_RejectsUnknownFields()
    {
        var file = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"renewDays\"", "\"renewDay\""));

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().Contain("renewDay");
    }

    [Test]
    public void Parse_ReadsDestroyObjectivesAndTheSquadCap()
    {
        var file = ContractFixtures.Parse(ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }", "foreman\", \"required\": true, \"tag\": \"target-squad\" }"));

        file.Errors.Should().BeEmpty();
        var template = file.Content!.Template("foreman-hit")!;
        template.Objectives[1].Should().Be(new ObjectiveOption("mark", "Assassinate the foreman", true, ObjectiveSpec.Destroy("target-squad")));
        template.MaxSquadmates.Should().Be(1);
        file.Content.Template("gateway-raid")!.MaxSquadmates.Should().BeNull();
    }

    [Test]
    public void Parse_ReadsMarkedAndSparedUnits()
    {
        var file = ContractFixtures.Parse(WithMark("\"tag\": \"marked\", \"need\": 2, \"reveal\": { \"fromDifficulty\": 4, \"within\": 60 } }, " +
            "{ \"id\": \"plain\", \"kind\": \"spare\", \"label\": \"Leave the rest\", \"tag\": \"plain\", \"lose\": 2, \"required\": false }"));

        file.Errors.Should().BeEmpty();
        file.Content!.Template("foreman-hit")!.Objectives.Skip(1).Select(o => o.Spec).Should().Equal(
            ObjectiveSpec.Destroy("marked") with { Need = 2, Reveal = new MarkReveal(4, 60) }, ObjectiveSpec.Spare("plain", 2));
    }

    [Test]
    public void Parse_RevealsMarksUpCloseAtEveryDifficultyUnlessItSaysFrom() =>
        ContractFixtures.Parse(WithMark("\"tag\": \"marked\", \"reveal\": {} }")).Content!.Template("foreman-hit")!.Objectives[1].Spec!.Reveal
            .Should().Be(new MarkReveal(1, MarkReveal.DefaultWithin));

    [TestCase("\"need\": 2 }", "need and reveal need a tag")]
    [TestCase("\"tag\": \"marked\", \"need\": 0 }", "need must be at least 1")]
    [TestCase("\"tag\": \"marked\", \"reveal\": { \"fromDifficulty\": 11 } }", "reveal.fromDifficulty must be from 1 to 10")]
    [TestCase("\"tag\": \"marked\", \"reveal\": { \"within\": 0 } }", "reveal.within must be positive")]
    [TestCase("\"tag\": \"marked\" }, { \"id\": \"all\", \"kind\": \"reach\", \"label\": \"Go\", \"place\": \"sectors\", \"need\": 1 }", "need is for kind destroy or escort")]
    [TestCase("\"tag\": \"marked\" }, { \"id\": \"all\", \"kind\": \"destroy\", \"label\": \"All\", \"tag\": \"marked\", \"reveal\": {} }", "must have the same reveal")]
    [TestCase("\"tag\": \"marked\" }, { \"id\": \"plain\", \"kind\": \"spare\", \"label\": \"Leave\", \"lose\": 1 }", "spare needs a tag")]
    [TestCase("\"tag\": \"marked\" }, { \"id\": \"plain\", \"kind\": \"spare\", \"label\": \"Leave\", \"tag\": \"plain\", \"lose\": \"all\" }", "lose must be a number of at least 1")]
    [TestCase("\"tag\": \"marked\" }, { \"id\": \"plain\", \"kind\": \"spare\", \"label\": \"Leave\", \"tag\": \"plain\", \"required\": true }", "spare can only be a bonus objective")]
    [TestCase("\"tag\": \"marked\" }, { \"id\": \"plain\", \"kind\": \"spare\", \"label\": \"Leave\", \"tag\": \"plain\", \"health\": 5 }", "health need kind protect")]
    [TestCase("\"tag\": \"marked\" }, { \"id\": \"plain\", \"kind\": \"spare\", \"label\": \"Leave\", \"tag\": \"plain\", \"stage\": 2 }", "a last stage without a required objective takes no spare")]
    public void Parse_ReportsBadMarkedAndSparedUnits(string objectives, string error) =>
        ContractFixtures.Parse(WithMark(objectives)).Errors.Should().ContainSingle().Which.Should().Contain(error);

    private static string WithMark(string objectives) =>
        ContractFixtures.WithDestroy.Replace("foreman\", \"required\": true }", $"foreman\", \"required\": true, {objectives}");

    [Test]
    public void Parse_PutsATemplateOnItsLayout()
    {
        var file = ContractFixtures.Parse(ContractFixtures.OnLayout);

        file.Errors.Should().BeEmpty();
        file.Content!.Template("quarry-hold")!.Should().BeEquivalentTo(new { Layout = "quarry", Map = "Quarry" });
        file.Content.Template("town-sweep")!.Layout.Should().BeNull();
    }

    [TestCase("\"layout\": \"quarry\"", "\"layout\": \"harbour\"", "no layout 'harbour'")]
    [TestCase("\"layout\": \"quarry\"", "\"layout\": \"quarry\", \"map\": \"Small Town\"", "leave map out")]
    [TestCase("\"Obj_Cargo\"", "\"Obj_Radar\"", "no targets of objective 'Obj_Radar'")]
    [TestCase("sector:Sector_Pit", "sector:Sector_Mill", "no sector 'Sector_Mill'")]
    [TestCase("\"sites\": 2, \"until\": 180, \"place\": \"sector:Sector_Pit\"", "\"structures\": \"Obj_Radar\", \"until\": 180", "no targets of objective 'Obj_Radar'")]
    [TestCase("\"kind\": \"protect\", \"label\": \"Hold the pit\", \"required\": true, \"sites\": 2, \"until\": 180, \"place\": \"sector:Sector_Pit\"",
        "\"kind\": \"recover\", \"label\": \"Take it\", \"deliverLabel\": \"Bring it\", \"required\": true, \"place\": \"sector:Sector_Pit\", \"deliverTo\": \"sector:Sector_Mill\"",
        "no sector 'Sector_Mill'")]
    public void Parse_LeavesOutATemplateItsLayoutDoesNotFit(string from, string to, string problem)
    {
        ContractFixtures.OnLayout.Should().Contain(from);
        var start = ContractFixtures.OnLayout.IndexOf("quarry-hold", System.StringComparison.Ordinal);
        var end = ContractFixtures.OnLayout.IndexOf("gateway-raid", System.StringComparison.Ordinal);
        var json = ContractFixtures.OnLayout[..start] + ContractFixtures.OnLayout[start..end].Replace(from, to) + ContractFixtures.OnLayout[end..];

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().ContainSingle().Which.Should().Contain("'quarry-hold'").And.Contain(problem);
        file.Content!.Templates.Select(t => t.Id).Should().Equal("gateway-raid", "town-sweep");
    }

    [Test]
    public void Parse_LeavesOutAConvoyTemplateOnALayoutWithoutConvoys()
    {
        var convoy = ContractFixtures.OnLayout.Replace("\"type\": \"defence\"", "\"type\": \"convoy\"");

        ContractFixtures.Parse(convoy).Errors.Should().BeEmpty();
        ContractFixtures.Parse(convoy, layout: MapFixtures.Layout() with { Convoys = [] }).Errors.Should().ContainSingle().Which.Should().Contain("has no convoys");
    }

    [Test]
    public void Parse_ReadsWhyAMapIsKeptAsMade()
    {
        var file = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"basePay\": 2000", "\"basePay\": 2000, \"asMade\": \"one way in\""));

        file.Errors.Should().BeEmpty();
        file.Content!.Template("town-sweep")!.AsMade.Should().Be("one way in");
        file.Content.Template("gateway-raid")!.AsMade.Should().BeNull();
    }

    [Test]
    public void Parse_ReportsAMapKeptAsMadeWithoutAReason() =>
        ContractFixtures.Parse(ContractFixtures.Json.Replace("\"basePay\": 2000", "\"basePay\": 2000, \"asMade\": \" \"")).Errors
            .Should().ContainSingle().Which.Should().Contain("'town-sweep'").And.Contain("asMade");

    [Test]
    public void Shipped_GoesUpToDifficulty8WhereATemplateReaches5() =>
        ContractFixtures.Shipped().Content!.Templates.Where(t => t.Difficulty.Max >= 5).Should().NotBeEmpty().And.OnlyContain(t => t.Difficulty.Max == 8);

    [Test]
    public void Shipped_OffersNoBonusEliminationBesideARequiredOne() =>
        ContractFixtures.Shipped().Content!.Templates
            .Where(t => t.Objectives.Any(o => o.Required && o.Label == "Elimination"))
            .Should().NotBeEmpty().And.OnlyContain(t => t.Objectives.All(o => o.Required || o.Label != "Elimination"));

    [Test]
    public void Shipped_KeepsTheMapAsMadeWhereATemplateNamesACompassDirection() =>
        ContractFixtures.Shipped().Content!.Templates
            .Where(t => t.Objectives.SelectMany(o => new[] { o.Label, o.Spec?.DeliverLabel })
                .Concat(t.Briefing.Select(l => l.Text)).Concat(t.Vars.Values.SelectMany(v => v)).Any(NamesDirection))
            .Should().NotBeEmpty().And.OnlyContain(t => t.AsMade != null);

    [Test]
    public void Shipped_NamesNoCompassDirectionInTheTextsTemplatesShare()
    {
        var contracts = ContractFixtures.Shipped().Content!;
        var briefings = BriefingFile.Parse(Content("briefings.json"), contracts).Content!;
        var forces = ForceFile.Parse(Content("forces.json"), contracts).Content!;
        var recipes = ForceRecipeFixtures.Shipped(contracts).Content!;

        briefings.Lines.Select(l => l.Text)
            .Concat(forces.Forces.SelectMany(f => f.Reinforcements).Select(r => r.Notice))
            .Concat(recipes.Recipes.SelectMany(r => r.Reinforcements).Select(r => r.Notice))
            .Where(NamesDirection).Should().BeEmpty();
    }

    private static bool NamesDirection(string? text) => text != null && Regex.IsMatch(text, @"\b(north|south|east|west)", RegexOptions.IgnoreCase);

    private static string Content(string name) =>
        System.IO.File.ReadAllText(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "Content", name));

    [Test]
    public void Parse_ReportsBadDestroyObjectivesAndSquadCaps()
    {
        var json = ContractFixtures.WithDestroy
            .Replace("foreman\", \"required\": true }", "foreman\", \"required\": true, \"seconds\": 5, \"tag\": \"\" }")
            .Replace("\"maxSquadmates\": 1", "\"maxSquadmates\": -1")
            .Replace("\"forces\": [\"haven-garrison\"]", "\"recipe\": \"none\"");

        var file = ContractFixtures.Parse(json);

        file.Errors.Should().HaveCount(4)
            .And.Contain(e => e.Contains("'mark'") && e.Contains("seconds"))
            .And.Contain(e => e.Contains("'mark'") && e.Contains("tag"))
            .And.Contain(e => e.Contains("'foreman-hit'") && e.Contains("maxSquadmates"))
            .And.Contain(e => e.Contains("'foreman-hit'") && e.Contains("forces"));
    }

    [Test]
    public void Parse_ReadsTemplateFilesInTheOrderGiven()
    {
        var content = Parse(("a.json", Templates(Template("second"), Template("first"))), ("b.json", Templates(Template("third")))).Content!;

        content.Templates.Select(t => t.Id).Should().Equal("second", "first", "third");
    }

    [Test]
    public void Parse_LeavesOutOnlyWhatHasProblemsAndNamesWhereItIs()
    {
        var file = Parse(
            ("a.json", Templates(Template("raid"), Template("hold").Replace("\"strike\"", "\"heist\""), Template("sweep"))),
            ("b.json", Templates(Template("raid"), Template("push"))),
            ("c.json", "{ nope"),
            ("d.json", """{ "schemaVersion": 9, "templates": [] }"""),
            ("e.json", Templates()));

        file.Content!.Templates.Select(t => (t.Id, t.Source)).Should().Equal(("raid", "a.json:2"), ("sweep", "a.json:14"), ("push", "b.json:8"));
        file.Content.IsPartial.Should().BeTrue();
        file.Errors.Should().HaveCount(4)
            .And.Contain(e => e.StartsWith("a.json:8: template 'hold': ") && e.Contains("'heist'"))
            .And.Contain(e => e.StartsWith("b.json:2: template 'raid': ") && e.Contains("used twice") && e.Contains("a.json:2"))
            .And.Contain(e => e.StartsWith("c.json: "))
            .And.Contain(e => e.StartsWith("d.json: ") && e.Contains("schemaVersion 9"));
    }

    [TestCase("\"days\": 2", "\"dayz\": 2", "line 12")]
    [TestCase("\"days\": 2", "\"days\": true", "line 12")]
    [TestCase("\"days\": 2", "\"days\": \"x\"", "line 12")]
    [TestCase("\"days\": 2", "\"days\": 2, \"asMade\": []", "asMade")]
    [TestCase("\"native\": \"industrial\"", "\"native\": []", "native")]
    [TestCase("\"objectives\": [", "\"objectives\": [ [],", "objectives[0]")]
    [TestCase("\"id\": \"hold\"", "\"bogus\": 1, \"id\": \"hold\"", "bogus")]
    [TestCase("\"days\": 2", "\"days\": 2.5", "line 12")]
    [TestCase("\"days\": 2", "\"days\": 99999999999", "line 12")]
    [TestCase("\"employers\": [\"militia\"]", "\"employers\": { \"one\": [1] }", "line 10")]
    [TestCase("\"name\": \"Town sweep\"", "\"name\": null", "'Name'")]
    [TestCase("\"objectives\": [", "\"objectives\": [ null,", "objectives or forces is empty")]
    [TestCase("\"targets\": [", "\"targets\": [ null, ", "targets")]
    [TestCase("\"days\": 2", "\"days\": 2, \"briefing\": [ null ]", "briefing[0]")]
    [TestCase("\"required\": true", "\"required\": true, \"kind\": \"protect\", \"sites\": 1, \"until\": 99999999999", "too large")]
    public void Parse_LeavesOutATemplateThatCantBeRead(string from, string to, string problem)
    {
        var broken = Template("hold");
        broken.Should().Contain(from);

        var file = Parse(("a.json", Templates(Template("raid"), broken.Replace(from, to), Template("sweep"))));

        file.Content!.Templates.Select(t => t.Id).Should().Equal("raid", "sweep");
        file.Errors.Should().ContainSingle().Which.Should().StartWith("a.json:8: template 'hold': ").And.Contain(problem).And.NotContain("\n");
    }

    [TestCase("\"days\": 2", "\"days\": true")]
    [TestCase("\"days\": 2", "\"dayz\": 2")]
    [TestCase("\"days\": 2", "\"days\": \"x\"")]
    [TestCase("\"id\": ", "\"id\": [], \"map\": ")]
    public void Parse_LeavesOutEveryTemplateThatCantBeRead(string from, string to)
    {
        var file = Parse(("a.json", Templates(Template("raid").Replace(from, to), Template("hold").Replace(from, to), Template("sweep"))));

        file.Content!.Templates.Select(t => t.Id).Should().Equal("sweep");
        file.Errors.Should().HaveCount(2).And.Contain(e => e.StartsWith("a.json:2: ")).And.Contain(e => e.StartsWith("a.json:8: "));
    }

    [Test]
    public void Parse_NeverThrowsForAValueOfAnotherKind()
    {
        var rich = JObject.Parse(ContractFixtures.WithBriefing)["templates"]!.First!;
        rich["objectives"]!.Last!.AddAfterSelf(JObject.Parse("""
            { "id": "depots", "kind": "protect", "label": "Hold", "stage": 2, "notice": "Hold.", "within": 5, "sites": 2, "place": "sectors", "health": 400.5,
              "lose": "all", "until": 240, "turrets": { "min": 2, "max": 6 }, "artillery": 1, "seconds": 3, "radius": 4, "clear": true, "tag": "a" }
            """));
        rich["timeLimitMinutes"] = JObject.Parse("""{ "min": 1, "max": 2 }""");
        rich["forces"] = new JArray("haven-garrison");
        rich["maxSquadmates"] = rich["recipe"] = rich["asMade"] = 1;
        string[] values = ["null", "true", "2", "2.5", "1e300", "99999999999", "99999999999999999999", "\"\"", "\"x\"", "\"2026-01-01T00:00:00\"", "[]", "[null]", "[[]]", "{}", "{ \"a\": 1 }"];

        foreach (var path in ((JObject)rich).Descendants().Where(t => t is not JProperty).Select(t => t.Path.Substring(rich.Path.Length + 1)).ToList())
        foreach (var value in values)
        {
            var changed = (JObject)rich.DeepClone();
            changed.SelectToken(path)?.Replace(JToken.Parse(value));

            var file = Parse(("a.json", Templates(changed.ToString(), changed.ToString(), Template("sweep"))));

            file.Content!.Template("sweep").Should().NotBeNull($"{path} = {value}");
        }
    }

    [TestCase("\"days\": 2", "\"days\": 2, \"recipe\": null, \"timeLimitMinutes\": null, \"maxSquadmates\": null, \"vars\": null, \"briefing\": null")]
    [TestCase("\"required\": true", "\"required\": true, \"kind\": null, \"within\": null, \"radius\": null")]
    public void Parse_TakesANullForAFieldThatCanBeLeftOut(string from, string to)
    {
        var file = Parse(("a.json", Templates(Template("raid").Replace(from, to))));

        file.Errors.Should().BeEmpty();
        file.Content!.Templates.Should().ContainSingle();
    }

    [TestCase("null")]
    [TestCase("\"raid\"")]
    [TestCase("[ { } ]")]
    public void Parse_LeavesOutWhatIsNoTemplate(string entry)
    {
        var file = Parse(("a.json", Templates(Template("raid"), entry, Template("sweep"))));

        file.Content!.Templates.Select(t => t.Id).Should().Equal("raid", "sweep");
        file.Errors.Should().ContainSingle().Which.Should().StartWith("a.json:8: ").And.Contain("object");
    }

    [TestCase("\"days\": 2", "\"days\" \"days\": 2")]
    [TestCase("\"days\": 2", "\"days\": 2 2")]
    [TestCase("\"basePay\": 2000", "\"basePay\": 2000 ]")]
    [TestCase("\"name\": \"Town", "\"name\": \"Town\" \"")]
    public void Parse_LeavesOutAFileThatIsntJson(string from, string to)
    {
        var broken = Template("hold");
        broken.Should().Contain(from);

        var file = Parse(("a.json", Templates(Template("raid"), broken.Replace(from, to), Template("sweep"))), ("b.json", Templates(Template("push"))));

        file.Content!.Templates.Select(t => t.Id).Should().Equal("push");
        file.Errors.Should().ContainSingle().Which.Should().StartWith("a.json: ").And.Contain("line");
    }

    [Test]
    public void Parse_KeepsTheFirstUseOfAnIdEvenWithProblems()
    {
        var file = Parse(("a.json", Templates(Template("raid").Replace("\"strike\"", "\"heist\""), Template("raid"))));

        file.Content!.Templates.Should().BeEmpty();
        file.Errors.Should().HaveCount(2).And.Contain(e => e.StartsWith("a.json:8: ") && e.Contains("a.json:2"));
    }

    [TestCase("[{ \"offers\": 0 }]", 7, "board.rings")]
    [TestCase("[]", 7, "board.rings")]
    [TestCase("[{ \"offers\": 3 }, { \"offers\": 1 }]", 7, "board.rings")]
    [TestCase("[{ \"days\": 3, \"offers\": 3 }, { \"days\": 1, \"offers\": 3 }, { \"offers\": 1 }]", 7, "board.rings")]
    [TestCase("[{ \"days\": 1, \"offers\": 3 }]", 7, "board.rings")]
    [TestCase("[{ \"offers\": 4 }]", 0, "board.renewDays")]
    public void Parse_HasNoContentWhenTheSettingsHaveProblems(string rings, int renewDays, string problem)
    {
        var file = ContractFixtures.Parse(ContractFixtures.Json.Replace("\"rings\": [{ \"offers\": 4 }], \"renewDays\": 7", $"\"rings\": {rings}, \"renewDays\": {renewDays}"));

        file.Content.Should().BeNull();
        file.Errors.Should().ContainSingle().Which.Should().StartWith("contracts.json: ").And.Contain(problem);
    }

    [Test]
    public void Parse_ReportsThatThereAreNoTemplates()
    {
        var file = Parse(("a.json", Templates()));

        file.Content!.Templates.Should().BeEmpty();
        file.Errors.Should().ContainSingle().Which.Should().Contain("no templates");
    }

    [Test]
    public void Without_LeavesOutTheTemplatesOfTheProblems()
    {
        var content = ContractFixtures.Content();
        var sweep = content.Template("town-sweep")!;

        content.Without([]).Should().BeSameAs(content);
        var partial = content.Without([new TemplateProblem(sweep, "one"), new TemplateProblem(sweep, "two")]);

        partial.Templates.Select(t => t.Id).Should().Equal(content.Templates.Select(t => t.Id).Where(id => id != "town-sweep"));
        (content.IsPartial, partial.IsPartial).Should().Be((false, true));
    }

    [TestCase("rearguard")]
    [TestCase("")]
    public void Shipped_HasNoFurtherProblemsWithATemplateOrEveryOneLeftOut(string leftOut)
    {
        var shipped = ContractFixtures.Shipped().Content!;
        shipped.Templates.Should().Contain(t => leftOut == "" || t.Id == leftOut);

        var contracts = shipped.Without(shipped.Templates.Where(t => leftOut == "" || t.Id == leftOut).Select(t => new TemplateProblem(t, "broken")).ToList());

        BriefingFile.Parse(Content("briefings.json"), contracts).Errors.Should().BeEmpty();
        ForceFile.Parse(Content("forces.json"), contracts).Errors.Should().BeEmpty();
        ForceRecipeFixtures.Shipped(contracts).Errors.Should().BeEmpty();
        CommsFixtures.Shipped(contracts).Errors.Should().BeEmpty();
    }

    [Test]
    public void Parse_ReadsVarsAndTheBriefing()
    {
        var file = ContractFixtures.Parse(ContractFixtures.WithBriefing);

        file.Errors.Should().BeEmpty();
        var template = file.Content!.Template("town-drop")!;
        template.Vars.Should().BeEquivalentTo(new Dictionary<string, string[]>
        {
            ["goods"] = ["fuel drums", "shell crates", "engine blocks"], ["clerk"] = ["Ruis", "Temme", "Vann"], ["gate"] = ["north gate"]
        });
        template.Briefing.Select(l => l.Text).Should().Equal("{target} {target:keeps|keep} {goods} at {map}.", "Ask for {clerk} at {map}.");
        template.Briefing.Select(l => l.When.Count).Should().Equal(0, 1);
        file.Content.Template("town-sweep")!.Briefing.Should().BeEmpty();
    }

    [TestCase("\"@clerks\"", "\"@bosses\"", "var 'clerk'", "@bosses")]
    [TestCase("\"north gate\"", "\"\"", "var 'gate'", "word")]
    [TestCase("\"north gate\"", "[]", "var 'gate'", "word")]
    [TestCase("\"north gate\"", "null", "var 'gate'", "word")]
    [TestCase("\"north gate\"", "\"{map} gate\"", "var 'gate'", "braces")]
    [TestCase("[\"fuel drums\",", "[\"@clerks\",", "var 'goods'", "@")]
    [TestCase("\"gate\":", "\"gate\": \"a\", \"map\":", "var 'map'", "{map}")]
    [TestCase("\"gate\":", "\"gate\": \"a\", \"my gate\":", "var 'my gate'", "letters")]
    [TestCase("Ask for {clerk}", "Ask for {boss}", "briefing line 2", "{boss}")]
    [TestCase("Ask for {clerk}", "Ask for {clerk", "briefing line 2", "brace")]
    [TestCase("\"target\": \"haven\"", "\"target\": \"raiders\"", "briefing line 2", "'raiders'")]
    [TestCase("{target} {target:keeps|keep}", "{timeLimit} minutes:", "briefing", "fallback")]
    [TestCase("Find the {goods}", "Find {objective}", "objective 'goods'", "{objective}")]
    [TestCase("to the {gate}", "to the {door}", "objective 'goods'", "{door}")]
    [TestCase("\"Town drop\"", "\"{map} drop\"", "name", "placeholders")]
    public void Parse_ReportsProblemsOfATemplatesTexts(string from, string to, string entry, string problem)
    {
        ContractFixtures.WithBriefing.Should().Contain(from);

        var file = ContractFixtures.Parse(ContractFixtures.WithBriefing.Replace(from, to));

        file.Content!.Template("town-drop").Should().BeNull();
        file.Content.Template("town-sweep").Should().NotBeNull();
        file.Errors.Should().ContainSingle().Which.Should().StartWith("templates.json:4: template 'town-drop': " + entry).And.Contain(problem);
    }

    private static ContractFile Parse(params (string Source, string Json)[] templates)
    {
        var settings = JObject.Parse(ContractFixtures.Json);
        settings.Remove("templates");
        return ContractFile.Parse(("contracts.json", settings.ToString()), templates, FactionFixtures.Factions(), ContractFixtures.Words, [], WorldFixtures.World());
    }

    // The first template is on line 2, and each starts a line.
    private static string Templates(params string[] templates) => $$"""{ "schemaVersion": 1, "templates": [{{"\n" + string.Join(",\n", templates)}} ] }""";

    // Six lines.
    private static string Template(string id) => $$"""
        {
          "id": "{{id}}", "name": "Town sweep", "mission": "CA_TownTurmoil", "map": "Small Town", "type": "strike",
          "native": "industrial", "employers": ["militia"], "targets": ["industrial"],
          "objectives": [ { "id": "Obj_Elimination", "label": "Elimination", "required": true } ],
          "difficulty": { "min": 1, "max": 2 }, "days": 2, "basePay": 2000
        }
        """;
}
