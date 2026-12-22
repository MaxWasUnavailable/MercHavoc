using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Feedback;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Tests.Feedback;

public class FeedbackReportTests
{
    private static string Report(FeedbackInput input) => FeedbackReport.Write(input);

    private static JObject Data(FeedbackInput input) => FeedbackFixtures.Data(Report(input));

    [Test]
    public void Write_WithoutAnOutfit_HoldsTheTextAndTheVersionsOnly()
    {
        var report = Report(FeedbackFixtures.Input());

        report.Should().StartWith("MercHavoc feedback\nBug, 2026-11-24 21:03\n\nThe radar never shows.\n\nVersion\n" +
                                  "  MercHavoc 0.5.3, MechHavoc 0.4.1.0, build abc123\n  Features: 40 checked, 0 disabled\n\nMods\n  One 1.0.0 (a.one)\n\n```json\n");
        Data(FeedbackFixtures.Input()).Properties().Select(p => p.Name).Should()
            .Equal("schemaVersion", "category", "written", "mod", "game", "gameBuild", "features", "disabledFeatures", "mods");
    }

    [Test]
    public void Write_NamesTheFeaturesTheSelfCheckDisabled()
    {
        var input = FeedbackFixtures.Input() with { Build = FeedbackFixtures.Build(new DisabledFeature("Squad drop", ["PodHandler.Drop", "PodHandler._pod"])) };

        Report(input).Should().Contain("  Features: 40 checked, 1 disabled\n  Disabled: Squad drop, missing PodHandler.Drop, PodHandler._pod\n");
        Data(input)["disabledFeatures"]!.ToString(Newtonsoft.Json.Formatting.None).Should()
            .Be("""[{"name":"Squad drop","missing":["PodHandler.Drop","PodHandler._pod"]}]""");
    }

    [Test]
    public void Write_ListsTheModsWithTheirProblems()
    {
        var input = FeedbackFixtures.Input() with
        {
            Build = FeedbackFixtures.Build() with
            {
                Plugins =
                [
                    new ReportedPlugin("a.one", "One", "1.0.0", true, []),
                    new ReportedPlugin("a.two", "Two", "2.1.0", true, ["Plugin [Two 2.1.0] targets a wrong version of BepInEx"]),
                    new ReportedPlugin(null, "Gone", "0.3.0", false, ["Plugin [Gone 0.3.0] is old", "Could not load [Gone 0.3.0] because it has missing dependencies: a.three"]),
                    new ReportedPlugin(null, "Unknown plugin", "", false, [])
                ]
            }
        };

        Report(input).Should().Contain(
            "\nMods\n  One 1.0.0 (a.one)\n  Two 2.1.0 (a.two)\n    Plugin targets a wrong version of BepInEx\n" +
            "  Gone 0.3.0, not loaded\n    Plugin is old\n    Could not load because it has missing dependencies: a.three\n  Unknown plugin, not loaded\n\n");
        Data(input)["mods"]!.Select(mod => mod.ToString(Newtonsoft.Json.Formatting.None)).Should().Equal(
            """{"id":"a.one","name":"One","version":"1.0.0","loaded":true,"problems":[]}""",
            """{"id":"a.two","name":"Two","version":"2.1.0","loaded":true,"problems":["Plugin targets a wrong version of BepInEx"]}""",
            """{"id":null,"name":"Gone","version":"0.3.0","loaded":false,"problems":["Plugin is old","Could not load because it has missing dependencies: a.three"]}""",
            """{"id":null,"name":"Unknown plugin","version":"","loaded":false,"problems":[]}""");
    }

    [Test]
    public void Write_WithoutReadableMods_SaysSo()
    {
        var input = FeedbackFixtures.Input() with { Build = FeedbackFixtures.Build() with { Plugins = null } };

        Report(input).Should().Contain("\nMods\n  not readable\n");
        Data(input).ContainsKey("mods").Should().BeFalse();
    }

    [Test]
    public void Write_OfAnOutfit_ReadsItsStatisticsUnitsAndStock()
    {
        var report = Report(FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit()));

        report.Should().Contain("\nOutfit\n  Dust Devils, scenario sight-unseen\n  Day 37 (month 2), 19,050 Scrip\n  Units: 2 owned, 2 lost, 1 sold\n")
            .And.Contain("  Sale: 2x, +11,450\n")
            .And.Contain("  Contracts: 5 settled, 2 completed, 2 failed, 1 abandoned\n  Reputation 8, up to D3\n")
            .And.Contain("  Planetary Militia: +6, Neutral\n")
            .And.Contain("\nUnits\n  #1 Creaker: Scout Car (scout-car-h0), hull 55%, in work until Day 15 (month 1)\n" +
                         "    left arm 30% (armor 0%), right arm destroyed\n    MG7, 2x Plating\n" +
                         "  #2 Rattler: Scout Car, hull 100%, ready\n    nothing\n")
            .And.Contain("\nStock\n  3x MG7\n  2x piece of Scout Car (scout-car-h0)\n");
    }

    [Test]
    public void Write_OfAnOutfit_ReadsTheLastContractWithItsDebrief()
    {
        Report(FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit())).Should().Contain(
            "\nLast contract\n  Raid for Planetary Militia (c-0): failed, unit lost, Day 11 (month 1)\n  0 Scrip (bonus 0), standing -2, reputation 0\n" +
            "  #1 Creaker: returned\n  #4 Spare: lost, items lost: MG7\n  Destroyed: 2x Grunt, Badger\n  Salvage: 0 of 1 picked from 1, still open\n")
            .And.NotContain("Current contract").And.NotContain("\nMission\n");
    }

    [Test]
    public void Write_InAMission_ReadsTheContractItsObjectivesAndItsForce()
    {
        Report(FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit(FeedbackFixtures.Mission()))).Should().Contain(
            "\nCurrent contract\n  Gateway raid for Planetary Militia against HIVE Industrial (c-1, template gateway-raid)\n" +
            "  D3 on Dune Gateway (SD_DuneGateway, turned), 10:00 limit, force none\n" +
            "\nMission\n  Deployed: #1 Creaker, #2 Rattler\n  2:05 played, 7:54 left, objective group 1\n" +
            "  Destroy Radar (Obj_Radar): completed\n  Destroy SAM (Obj_SAM, bonus): active\n" +
            "  Force: 9 fielded, 5 destroyed, 4 alive\n  Enemies alive: 4, kills: 5\n  Squadmates: 1 alive, 0 lost, unit health 62%\n" +
            "  Arriving: force respawn 'Patrol' #3\n");
    }

    [TestCase(null, false)]
    [TestCase(ObjectiveProgress.Inactive, false)]
    [TestCase(ObjectiveProgress.Active, true)]
    public void Write_NamesAHiddenObjectiveOnceItHasStarted(ObjectiveProgress? progress, bool named)
    {
        var mission = FeedbackFixtures.Mission();
        mission = mission with
        {
            Contract = mission.Contract with { Objectives = [..mission.Contract.Objectives, new ContractObjective("last", "Pick up the box", false, null) { Stage = 2, Hidden = true }] },
            Snapshot = mission.Snapshot! with
            {
                Objectives = progress is { } p ? [..mission.Snapshot.Objectives, new ObjectiveStatus("last", false, p)] : mission.Snapshot.Objectives
            }
        };
        var input = FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit(mission));

        Report(input).Contains("Pick up the box (last, bonus)").Should().Be(named);
        Data(input)["objectives"]!.Any(o => o["id"]!.Value<string>() == "last").Should().Be(named);
    }

    [Test]
    public void Write_OfAnOutfit_RepeatsItAsData()
    {
        var data = Data(FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit(FeedbackFixtures.Mission())));

        data["schemaVersion"]!.Value<int>().Should().Be(2);
        data["outfit"]!.ToString(Newtonsoft.Json.Formatting.None).Should().Be(
            """{"name":"Dust Devils","scenario":"sight-unseen","foundingSeed":"987654321","day":37,"funds":19050,"end":null,"unitsOwned":2,"unitsLost":2,"unitsSold":1,"contractsSettled":5,"contractsCompleted":2,"contractsFailed":2,"contractsAbandoned":1}""");
        data["boardSeed"]!.Value<string>().Should().Be("4242");
        data["units"]!.Should().HaveCount(2);
        data["units"]![0]!["modules"]![1]!.ToString(Newtonsoft.Json.Formatting.None).Should().Be("""{"mount":0,"item":"plate-guid","name":"Plating","slot":1}""");
        data["contract"]!["template"]!.Value<string>().Should().Be("gateway-raid");
        data["contract"]!["turned"]!.Value<bool>().Should().BeTrue();
        data["objectives"]!.Select(o => o["progress"]!.Value<string>()).Should().Equal("Completed", "Active");
        data["mission"]!["forceLiving"]!.Value<int>().Should().Be(4);
        data["lastContract"]!["ending"]!.Value<string>().Should().Be("UnitLost");
    }

    [Test]
    public void Write_WithoutReadableContracts_SaysSo()
    {
        var input = FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit() with { Contracts = null });

        Report(input).Should().Contain("  Contracts: not readable\n").And.NotContain("Last contract");
        Data(input).ContainsKey("reputation").Should().BeFalse();
    }

    [Test]
    public void Write_WithoutText_LeavesItOut() =>
        Report(FeedbackFixtures.Input("  \n ")).Should().StartWith("MercHavoc feedback\nBug, 2026-11-24 21:03\n\nVersion\n");

    [Test]
    public void Write_LeavesTheDataTheOnlyCodeBlock()
    {
        var input = FeedbackFixtures.Input("Log:\n```json\n{}\n```\n~~~~\nend", FeedbackFixtures.Outfit() with { Name = "```json" });

        Report(input).Should().Contain("\n\nLog:\n``json\n{}\n``\n~~\nend\n\nVersion\n");
        Data(input)["outfit"]!["name"]!.Value<string>().Should().Be("``json");
    }

    [Test]
    public void Write_PutsANameOnOneLine() =>
        Report(FeedbackFixtures.Input(outfit: FeedbackFixtures.Outfit() with { Name = "Dust\v\f Dev\u2028ils\u0085 \0Two" }))
            .Should().Contain("  Dust Dev ils Two, scenario sight-unseen\n");

    [Test]
    public void FileName_HasTheDateAndTheOutfitsSlug()
    {
        FeedbackReport.FileName(FeedbackFixtures.Written, "Dust-Devils").Should().Be("feedback-20261124-210312-Dust-Devils.txt");
        FeedbackReport.FileName(FeedbackFixtures.Written, null).Should().Be("feedback-20261124-210312.txt");
    }
}
