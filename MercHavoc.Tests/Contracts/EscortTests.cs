using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using Newtonsoft.Json;

namespace MercHavoc.Tests.Contracts;

public class EscortTests
{
    private const string Hold = """{ "id": "hold", "kind": "survive", "label": "Hold out", "required": true, "seconds": 180 }""";

    private const string Reserves =
        """{ "id": "reserves", "kind": "escort", "label": "Walk the reserves out", "required": true, "variant": "mule", "count": 3, "need": 2 }""";

    private const string Patch = """{ "id": "patch", "kind": "work", "label": "Patch them up", "required": true, "place": "sectors", "seconds": 10 }""";

    private const string AllOfThem = """{ "id": "all", "kind": "escort", "label": "Bring all of them", "required": false, "of": "reserves" }""";

    private static ObjectiveCheck Check(EscortTerms terms, bool required = true) =>
        ObjectiveCheck.For(new ContractObjective("reserves", "Walk the reserves out", required, ObjectiveSpec.Escorting(terms)));

    private static ObjectiveInput Tally(int home, int lost) => new(1, null) { Escorted = new EscortTally(home, lost) };

    private static ContractFile Parse(params string[] objectives) =>
        ContractFixtures.Parse(Regex.Replace(ContractFixtures.WithObjectiveKinds.Replace(Hold, string.Join(",\n", objectives)), ",\\s*\\{ \"id\": \"relay\"[^}]*\\}", ""));

    [Test]
    public void Check_WithANeed_CompletesOnceAsManyAreHome()
    {
        var check = Check(new EscortTerms("mule", 3, Need: 2));

        check.Update(new ObjectiveInput(1, null));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 0, Quota = 2 });
        check.Update(Tally(1, 1));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 1, Quota = 2 });

        check.Update(Tally(2, 1));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 2 });
    }

    [Test]
    public void Check_WithANeed_FailsOnceTooFewAreLeft()
    {
        var check = Check(new EscortTerms("mule", 3, Need: 2));

        check.Update(Tally(0, 2));

        check.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void Check_ForAll_FailsWithTheFirstLossAndCompletesWithAllHome()
    {
        var all = Check(new EscortTerms("mule", 3) { Of = "reserves" }, required: false);
        all.Update(Tally(2, 0));
        all.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 2, Quota = 3 });
        all.Update(Tally(3, 0));
        all.State.Should().Be(ObjectiveCheckState.Completed);

        var single = Check(new EscortTerms("mule", 1));
        single.Update(Tally(0, 1));
        single.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void Parse_ReadsAnEscortAndOneForAllOfItsUnits()
    {
        var file = Parse(Reserves, AllOfThem, """{ "id": "courier", "kind": "escort", "label": "Bring the courier", "variant": "scout", "to": "site" }""");

        file.Errors.Should().ContainSingle().Which.Should().Contain("'courier'").And.Contain("site");
        var objectives = ContractFixtures.Parse(ContractFixtures.WithObjectiveKinds.Replace(Hold, $"{Reserves},\n{AllOfThem}")).Content!
            .Template("hold-the-town")!.Objectives;
        objectives[1].Spec.Should().Be(ObjectiveSpec.Escorting(new EscortTerms("mule", 3, Need: 2)));
        objectives[2].Spec.Should().Be(ObjectiveSpec.Escorting(new EscortTerms("mule", 3) { Of = "reserves" }));
        objectives[1].Spec!.Escort!.Destination.Should().Be(new ForcePlacement(ForcePlacementKind.NearExtraction));
    }

    [TestCase("\"variant\": \"mule\", \"count\": 5", "count must be from 1 to 4")]
    [TestCase("\"variant\": \"mule\", \"count\": 2, \"need\": 3", "need must be from 1 to its count")]
    [TestCase("\"count\": 2", "escort needs a variant or of")]
    [TestCase("\"variant\": \"mule\", \"to\": \"sectors\"", "to must be nearExtraction or site")]
    [TestCase("\"variant\": \"mule\", \"place\": \"sectors\"", "escort takes no")]
    [TestCase("\"of\": \"reserves\", \"variant\": \"mule\"", "of takes no variant, count, to, stranded, hull, column or byDifficulty")]
    [TestCase("\"of\": \"reserves\", \"hull\": 0.5", "of takes no variant, count, to, stranded, hull, column or byDifficulty")]
    [TestCase("\"of\": \"reserves\", \"byDifficulty\": [{ \"difficulty\": { \"min\": 2 }, \"weapons\": true }]", "of takes no")]
    [TestCase("\"variant\": \"mule\", \"byDifficulty\": [{ \"difficulty\": { \"min\": 2 } }]", "byDifficulty: each needs a variant or weapons")]
    [TestCase("\"variant\": \"mule\", \"byDifficulty\": [{ \"difficulty\": { \"min\": 6, \"max\": 4 }, \"weapons\": true }]", "byDifficulty: each difficulty must be a range within 1 to 10")]
    [TestCase("\"variant\": \"mule\", \"byDifficulty\": [{ \"difficulty\": { \"max\": 11 }, \"weapons\": true }]", "byDifficulty: each difficulty must be a range within 1 to 10")]
    [TestCase("\"variant\": \"mule\", \"byDifficulty\": [{ \"difficulty\": { \"min\": 7 }, \"variant\": \"ox\" }, { \"difficulty\": { \"max\": 7 }, \"weapons\": true }]", "byDifficulty: the difficulty ranges must not overlap")]
    [TestCase("\"variant\": \"mule\", \"column\": true, \"to\": \"nearExtraction\"", "a column takes no to or stranded")]
    [TestCase("\"variant\": \"mule\", \"hull\": 0", "hull must be above 0 and at most 1")]
    [TestCase("\"variant\": \"mule\", \"hull\": 1.5", "hull must be above 0 and at most 1")]
    [TestCase("\"variant\": \"mule\", \"stranded\": \"hold\"", "stranded 'hold' must name a required work objective of its stage")]
    [TestCase("\"of\": \"hold\"", "must name an escort objective of the same stage")]
    [TestCase("\"of\": \"reserves\", \"need\": 4", "need must be from 1 to the 3 units")]
    [TestCase("\"variant\": \"mule\", \"stage\": 2, \"notice\": \"Go.\"", "an escort can only be in stage 1")]
    public void Parse_ReportsBadEscorts(string parameters, string error)
    {
        var file = Parse(Reserves, """{ "id": "hold", "kind": "survive", "label": "Hold out", "required": true, "seconds": 180 }""",
            $$"""{ "id": "other", "kind": "escort", "label": "Escort", {{parameters}} }""");

        file.Errors.Should().ContainSingle().Which.Should().Contain("'other'").And.Contain(error);
    }

    [TestCase("\"variant\": \"mule\"")]
    [TestCase("\"byDifficulty\": [{ \"difficulty\": { \"min\": 2 }, \"weapons\": true }]")]
    public void Parse_ReportsEscortParametersOnAnotherKind(string parameter) =>
        Parse($$"""{ "id": "hold", "kind": "survive", "label": "Hold out", "required": true, "seconds": 180, {{parameter}} }""")
            .Errors.Should().ContainSingle().Which.Should().Contain("variant, count, to, of, stranded, hull, column and byDifficulty need kind escort");

    [Test]
    public void Parse_ReadsAColumn_AndItsBonusDrivesAsOne()
    {
        var file = Parse(Reserves.Replace("\"need\": 2", "\"need\": 2, \"column\": true"), AllOfThem);

        file.Errors.Should().BeEmpty();
        var objectives = file.Content!.Template("hold-the-town")!.Objectives;
        objectives.Single(o => o.Id == "reserves").Spec!.Escort.Should().Be(new EscortTerms("mule", 3, Need: 2) { Column = true });
        objectives.Single(o => o.Id == "all").Spec!.Escort!.Column.Should().BeTrue();
    }

    [Test]
    public void Parse_ReadsAStrandedStartAtReducedHull()
    {
        var file = Parse(Patch, Reserves.Replace("\"need\": 2", "\"need\": 2, \"stranded\": \"patch\", \"hull\": 0.4"), AllOfThem);

        file.Errors.Should().BeEmpty();
        var objectives = file.Content!.Template("hold-the-town")!.Objectives;
        objectives.Single(o => o.Id == "reserves").Spec!.Escort.Should().Be(new EscortTerms("mule", 3, Need: 2) { Stranded = "patch", Hull = 0.4 });
        objectives.Single(o => o.Id == "all").Spec!.Escort!.Stranded.Should().Be("patch");
    }

    [Test]
    public void Parse_ReportsAStrandedStartAtABonusWork() =>
        Parse(Patch.Replace("\"required\": true", "\"required\": false"), Reserves.Replace("\"need\": 2", "\"need\": 2, \"stranded\": \"patch\""))
            .Errors.Should().ContainSingle().Which.Should().Contain("stranded 'patch' must name a required work objective of its stage");

    [Test]
    public void Parse_ReportsAStrandedStartAtAWorkOfAnotherStage() =>
        Parse(Patch.Replace("\"required\": true", "\"required\": true, \"stage\": 2, \"notice\": \"Go.\""), Reserves.Replace("\"need\": 2", "\"need\": 2, \"stranded\": \"patch\""))
            .Errors.Should().ContainSingle().Which.Should().Contain("stranded 'patch' must name a required work objective of its stage");

    [Test]
    public void Parse_ReadsVariantsByDifficulty_AndTheirBonusFieldsTheSame()
    {
        var file = Parse(Reserves.Replace("\"need\": 2", "\"need\": 2" + """, "byDifficulty": [{ "difficulty": { "max": 3 }, "weapons": true }, { "difficulty": { "min": 7 }, "variant": "ox" }]"""), AllOfThem);

        file.Errors.Should().BeEmpty();
        var objectives = file.Content!.Template("hold-the-town")!.Objectives;
        objectives.Single(o => o.Id == "reserves").Spec!.Escort!.ByDifficulty.Should().BeEquivalentTo(
            [new EscortChoice(new IntRange(1, 3), Weapons: true), new EscortChoice(new IntRange(7, 10), "ox")]);
        objectives.Single(o => o.Id == "all").Spec!.Escort!.Fielded(8).Should().Be(new EscortFielding("ox", false));
    }

    [Test]
    public void Fielded_IsTheChoiceForTheDifficulty_ElseTheVariantWithoutWeapons()
    {
        var terms = new EscortTerms("mule", 3)
        {
            ByDifficulty = [new EscortChoice(new IntRange(1, 3), Weapons: true), new EscortChoice(new IntRange(7, 10), "ox")]
        };

        terms.Fielded(3).Should().Be(new EscortFielding("mule", true));
        terms.Fielded(5).Should().Be(new EscortFielding("mule", false));
        terms.Fielded(7).Should().Be(new EscortFielding("ox", false));
        new EscortTerms("mule", 3).Fielded(7).Should().Be(new EscortFielding("mule", false));
    }

    [Test]
    public void StartHealth_IsTheHullShareOfFull_AndAtLeastOne()
    {
        new EscortTerms("mule", 1).StartHealth(500).Should().Be(500);
        new EscortTerms("mule", 1) { Hull = 0.4 }.StartHealth(500).Should().BeApproximately(200, 0.001);
        new EscortTerms("mule", 1) { Hull = 0.001 }.StartHealth(500).Should().Be(1);
    }

    [Test]
    public void Parse_ReportsAPlaceNearAnEscortObjective() =>
        Parse(Reserves, """{ "id": "scout", "kind": "reach", "label": "Scout ahead", "required": false, "place": "nearObjective:reserves" }""")
            .Errors.Should().ContainSingle().Which.Should().Contain("'scout'").And.Contain("escort objective, which has no place");

    [Test]
    public void UnknownVariants_NamesTheTemplatesOfVariantsThatArentThere()
    {
        var content = Parse(Reserves).Content!;

        EscortTerms.UnknownVariants(content, ["mule"]).Should().BeEmpty();
        EscortTerms.UnknownVariants(content, ["scout"]).Should().ContainSingle()
            .Which.ToString().Should().Contain("hold-the-town").And.Contain("'reserves'").And.Contain("'mule'");
    }

    [Test]
    public void UnknownVariants_NamesAVariantForADifficultyThatIsntThere()
    {
        var content = Parse(Reserves.Replace("\"need\": 2", "\"need\": 2" + """, "byDifficulty": [{ "difficulty": { "min": 7 }, "variant": "ox" }]""")).Content!;

        EscortTerms.UnknownVariants(content, ["mule", "ox"]).Should().BeEmpty();
        EscortTerms.UnknownVariants(content, ["mule"]).Should().ContainSingle().Which.ToString().Should().Contain("'ox'");
    }

    [Test]
    public void Spec_SurvivesTheContractsDocument()
    {
        var spec = ObjectiveSpec.Escorting(new EscortTerms("mule", 3, new ForcePlacement(ForcePlacementKind.Site), 2) { Of = "reserves", Stranded = "patch", Hull = 0.4 });

        JsonConvert.DeserializeObject<ObjectiveSpec>(JsonConvert.SerializeObject(spec)).Should().Be(spec);
    }

    [Test]
    public void Spec_WithVariantsByDifficulty_SurvivesTheContractsDocument()
    {
        var terms = new EscortTerms("mule", 3) { ByDifficulty = [new EscortChoice(new IntRange(7, 10), "ox", true)] };

        JsonConvert.DeserializeObject<ObjectiveSpec>(JsonConvert.SerializeObject(ObjectiveSpec.Escorting(terms)))!.Escort!.Fielded(8)
            .Should().Be(new EscortFielding("ox", true));
    }

    [Test]
    public void Walk_PutsTheFirstBehindTheSquadAndTheRestInFile()
    {
        EscortWalk.FollowDistance(0, 12f, false, 6f).Should().Be(12f);
        EscortWalk.FollowDistance(0, 12f, true, 6f).Should().Be(18f);
        EscortWalk.FollowDistance(2, 12f, true, 6f).Should().Be(6f);
        EscortWalk.IsHome(new Vector2(40, 0), Vector2.Zero).Should().BeTrue();
        EscortWalk.IsHome(new Vector2(50, 0), Vector2.Zero).Should().BeFalse();
        EscortWalk.Name("Mule R-1", 2, 3).Should().Be("Mule R-1 #2");
        EscortWalk.Name("Mule R-1", 1, 1).Should().Be("Mule R-1");
    }

    [Test]
    public void Walk_StandsWithinItsDistanceAndElseWalksToItOnItsSide()
    {
        EscortWalk.Place(Vector2.Zero, new Vector2(-10f, 0f), 12f, (_, _) => true).Should().Be(new Vector2(-10f, 0f));
        EscortWalk.Place(Vector2.Zero, new Vector2(0f, -30f), 12f, (_, _) => true).Should().Be(new Vector2(0f, -12f));
    }

    [Test]
    public void Walk_HeadsForWhomItFollowsWhileAWallStandsBetween()
    {
        EscortWalk.Place(Vector2.Zero, new Vector2(-10f, 0f), 12f, (_, _) => false).Should().Be(Vector2.Zero);
        EscortWalk.Place(Vector2.Zero, new Vector2(-5f, 0f), 12f, (_, _) => false).Should().Be(new Vector2(-5f, 0f));
        EscortWalk.Place(Vector2.Zero, new Vector2(0f, -30f), 12f, (from, to) => to.Y < -20f).Should().Be(Vector2.Zero);
    }

    [Test]
    public void Stall_MovesAUnitThatGotNowhereOnceThePlayerIsOutOfSight()
    {
        var stall = new EscortStall();
        var at = new Vector2(10, 10);

        stall.Update(0, at, true, 30).Should().BeFalse();
        stall.Update(EscortStall.Window, at + Vector2.UnitX, true, 30).Should().BeFalse();
        stall.Update(EscortStall.Window + 1, at, true, EscortStall.PlayerClear + 1).Should().BeTrue();
        stall.Update(EscortStall.Window + 2, at, true, EscortStall.PlayerClear + 1).Should().BeFalse();
    }

    [Test]
    public void Stall_LeavesAUnitThatMovesOrNeedNot()
    {
        var stall = new EscortStall();

        stall.Update(0, Vector2.Zero, true, 100);
        stall.Update(EscortStall.Window - 1, new Vector2(EscortStall.Progress + 1, 0), true, 100);
        stall.Update(EscortStall.Window + 1, new Vector2(EscortStall.Progress + 1, 0), true, 100).Should().BeFalse();

        stall.Update(EscortStall.Window * 2, new Vector2(EscortStall.Progress + 1, 0), false, 100).Should().BeFalse();
        stall.Update(EscortStall.Window * 3 + 2, new Vector2(EscortStall.Progress + 1, 0), true, 100).Should().BeFalse();
    }

    [Test]
    public void Parse_ReportsABadStrandedStartOnceWhenABonusCountsItsUnits() =>
        Parse(Patch.Replace("\"required\": true", "\"required\": false"), Reserves.Replace("\"need\": 2", "\"need\": 2, \"stranded\": \"patch\""), AllOfThem)
            .Errors.Should().ContainSingle().Which.Should().Contain("stranded 'patch' must name a required work objective of its stage");

    [Test]
    public void Parse_ReportsAStrandedStartAtItsDestination() =>
        Parse(Patch.Replace("\"place\": \"sectors\"", "\"place\": \"nearExtraction\""), Reserves.Replace("\"need\": 2", "\"need\": 2, \"stranded\": \"patch\""))
            .Errors.Should().ContainSingle().Which.Should().Contain("stranded 'patch' must not be at its destination");

    [Test]
    public void StrandedWaves_GoForTheUnitsOnceThePlayerHasBeenNear()
    {
        var waves = new StrandedWaves();

        waves.Update(null).Should().BeFalse();
        waves.Update(StrandedWaves.Near + 1).Should().BeFalse();
        waves.Update(StrandedWaves.Near).Should().BeTrue();
        waves.Update(StrandedWaves.Near * 3).Should().BeTrue();
    }

    [Test]
    public void StrandedWaves_LeaveStrandedUnitsUnnoticedUntilThePlayerHasBeenNear()
    {
        var waves = new StrandedWaves();

        waves.Unnoticed(true).Should().BeTrue();
        waves.Unnoticed(false).Should().BeFalse();
        waves.Update(StrandedWaves.Near);
        waves.Unnoticed(true).Should().BeFalse();
    }

    [Test]
    public void StrandedWaves_WaitOnlyWhileStrandedUnitsAreOnTheirWayAndNotDrawn()
    {
        var waves = new StrandedWaves();

        waves.Waiting(true, 3).Should().BeTrue();
        waves.Waiting(true, 0).Should().BeFalse("every unit is lost");
        waves.Waiting(false, 3).Should().BeFalse();
        waves.Update(StrandedWaves.Near);
        waves.Waiting(true, 3).Should().BeFalse();
    }

    [Test]
    public void AssaultAim_IsTheNearestSiteElseThePlayerUnlessStrandedUnitsWait()
    {
        Vector2[] sites = [new(100, 0), new(20, 0)];
        var player = new Vector2(0, 50);

        AssaultAim.Target(Vector2.Zero, sites, true, player).Should().Be(new Vector2(20, 0));
        AssaultAim.Target(Vector2.Zero, [], false, player).Should().Be(player);
        AssaultAim.Target(Vector2.Zero, [], true, player).Should().BeNull();
    }

    [Test]
    public void HuntAim_IsThePlayerUnlessStrandedUnitsWait()
    {
        var player = new Vector2(0, 50);

        HuntAim.Target(false, player).Should().Be(player);
        HuntAim.Target(true, player).Should().BeNull();
        HuntAim.Target(false, null).Should().BeNull();
    }

    [Test]
    public void Exit_IsOneAtLeastTheLeastWalkFromTheDrop()
    {
        Vector2[] exits = [new(50, 0), new(EscortWalk.LeastWalk, 0), new(0, EscortWalk.LeastWalk + 100)];

        EscortWalk.Exit(Vector2.Zero, exits, 0).Should().Be(1);
        EscortWalk.Exit(Vector2.Zero, exits, 0.99).Should().Be(2);
    }

    [Test]
    public void Exit_IsTheFarthestWhenNoneIsFarEnough() =>
        EscortWalk.Exit(Vector2.Zero, [new Vector2(50, 0), new Vector2(0, 80), new Vector2(10, 0)], 0.5).Should().Be(1);
}
