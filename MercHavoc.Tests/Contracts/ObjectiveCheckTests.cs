using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ObjectiveCheckTests
{
    private static ObjectiveCheck Survive(int seconds) =>
        ObjectiveCheck.For(new ContractObjective("hold", "Hold out", true, ObjectiveSpec.Survive(seconds)));

    private static ObjectiveCheck Reach(double radius) =>
        ObjectiveCheck.For(new ContractObjective("relay", "Reach the relay", false, ObjectiveSpec.Reach(ForcePlacement.Sectors, radius)));

    private static ObjectiveCheck Destroy() =>
        ObjectiveCheck.For(new ContractObjective("mark", "Assassinate the foreman", true, ObjectiveSpec.Destroy("target-squad")));

    private static Vector2 AsIs(Vector2 place) => place;

    private static ObjectiveInput Tally(TargetTally targets) => new(1, null) { Targets = targets };

    [Test]
    public void Survive_CountsDownAndCompletesOnceItsTimeIsHeld()
    {
        var check = Survive(120);
        check.Label.Should().Be("Hold out 2:00");

        check.Update(new ObjectiveInput(30.5, null));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Hold out 1:30", Progress = 30, Quota = 120 });

        check.Update(new ObjectiveInput(89.5, null));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Label = "Hold out 0:00", Progress = 120 });
    }

    [Test]
    public void Reach_CompletesOnceThePlayersUnitIsWithinTheRadius()
    {
        var check = Reach(25);
        check.Should().BeEquivalentTo(new { Label = "Reach the relay", Progress = 0, Quota = 1 });

        check.Update(new ObjectiveInput(1, null));
        check.Update(new ObjectiveInput(1, 40));
        check.State.Should().Be(ObjectiveCheckState.Active);

        check.Update(new ObjectiveInput(1, 24));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 1 });
    }

    private static ObjectiveCheck Protect(ProtectTerms terms, bool required = true) =>
        ObjectiveCheck.For(new ContractObjective("depots", "Protect the depots", required, ObjectiveSpec.Protecting(terms)));

    private static ObjectiveInput Sites(int total, int lost, double seconds = 1) => new(seconds, null) { SitesTotal = total, SitesLost = lost };

    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(null, 3)]
    public void Protect_FailsOnceItsLossesAreReached(int? losses, int failsAt)
    {
        var check = Protect(new ProtectTerms(3, Losses: losses, Seconds: 300));

        check.Update(Sites(3, failsAt - 1));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 4 - failsAt, Quota = 3 });

        check.Update(Sites(3, failsAt));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Failed, Progress = 3 - failsAt });
    }

    [Test]
    public void Protect_CompletesAfterItsSecondsAndShowsTheTimeLeft()
    {
        var check = Protect(new ProtectTerms(2, Seconds: 90));
        check.Label.Should().Be("Protect the depots 1:30");

        check.Update(Sites(2, 0, 60));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Protect the depots 0:30", Progress = 2, Quota = 2 });

        check.Update(Sites(2, 0, 30));

        check.State.Should().Be(ObjectiveCheckState.Completed);
    }

    [Test]
    public void Protect_UntilClearedCompletesOnceTheAreaIsSafeAfterTheForceFielded()
    {
        var check = Protect(new ProtectTerms(1, UntilCleared: true));
        check.Update(Sites(1, 0) with { AreaSafe = true, Force = new TargetTally(0, 0) });
        check.Update(Sites(1, 0) with { Force = new TargetTally(4, 2) });
        check.State.Should().Be(ObjectiveCheckState.Active);

        check.Update(Sites(1, 0) with { AreaSafe = true, Force = new TargetTally(4, 4) });

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Label = "Protect the depots" });
    }

    [Test]
    public void Protect_UntilClearedFailsWhenTheForceCantFieldAnyUnit()
    {
        var check = Protect(new ProtectTerms(1, UntilCleared: true));

        check.Update(Sites(1, 0) with { AreaSafe = true, Force = new TargetTally(0, 0, Unfieldable: true) });

        check.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void Protect_FailsWithNothingToProtect()
    {
        var check = Protect(new ProtectTerms(0, "Obj_Radar", Seconds: 60));

        check.Update(Sites(0, 0));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Failed, Progress = 0, Quota = 0 });
    }

    [Test]
    public void Protect_CompletesWithTheMissionWhileItsSitesStand()
    {
        var intact = Protect(new ProtectTerms(2), required: false);
        var lost = Protect(new ProtectTerms(2), required: false);
        intact.Update(Sites(2, 0, 600));
        intact.State.Should().Be(ObjectiveCheckState.Active);

        intact.Update(Sites(2, 0) with { MissionCompleted = true });
        lost.Update(Sites(2, 1) with { MissionCompleted = true });

        intact.State.Should().Be(ObjectiveCheckState.Completed);
        lost.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void ProtectSites_AreSeededAndClusteredAroundTheFirst()
    {
        Vector2[] places = [new(500, 0), new(-700, 0), new(520, 30), new(-720, 40), new(480, -60), new(-680, -50)];

        var sites = ObjectivePlaces.Sites(places, new Vector2(10, 10), "c-1/depots", 3, AsIs);

        sites.Should().HaveCount(3).And.OnlyHaveUniqueItems();
        sites.Should().BeEquivalentTo(ObjectivePlaces.Sites(places, new Vector2(10, 10), "c-1/depots", 3, AsIs), o => o.WithStrictOrdering());
        sites[0].Should().Be(places[ObjectivePlaces.Pick(places, new Vector2(10, 10), "c-1/depots")]);
        sites.Skip(1).Should().OnlyContain(s => Vector2.Distance(s, sites[0]) < 100);
    }

    [Test]
    public void ProtectSites_SurroundTheOnlyPlaceWhenThereAreTooFew()
    {
        var sites = ObjectivePlaces.Sites([new Vector2(300, 0)], null, "c-1/depots", 3, AsIs);

        sites.Should().HaveCount(3).And.OnlyHaveUniqueItems();
        sites[0].Should().Be(new Vector2(300, 0));
        sites.Should().OnlyContain(s => Vector2.Distance(s, new Vector2(300, 0)) <= ObjectivePlaces.SiteSpacing + 0.01f);
    }

    [Test]
    public void ProtectSites_StartNearestThePlayersUnitWhenAsked()
    {
        Vector2[] places = [new(500, 0), new(100, 0), new(-700, 0), new(130, 10)];

        var sites = ObjectivePlaces.Sites(places, new Vector2(0, 0), "c-1/depots", 2, AsIs, nearPlayer: true);

        sites.Should().Equal(new Vector2(100, 0), new Vector2(130, 10));
    }

    [Test]
    public void ProtectSites_KeepOffTheSitesOfOtherObjectives()
    {
        Vector2[] places = [new(300, 0), new(600, 0)];

        var sites = ObjectivePlaces.Sites(places, null, "c-1/spare", 2, AsIs, [new Vector2(300, 0), new Vector2(600, 0)]);

        sites.Should().HaveCount(2).And.OnlyHaveUniqueItems();
        sites.Should().OnlyContain(s => places.All(p => Vector2.Distance(s, p) >= ObjectivePlaces.SiteSpacing / 2));
    }

    [Test]
    public void SitesAndSpots_KeepTheirSpacingAtTheEdgeOfTheMap()
    {
        var map = new MapExtent(Vector2.Zero, new Vector2(700, 400));
        Vector2[] exit = [new(698, 204)];

        var sites = ObjectivePlaces.Sites(exit, null, "c-1/depots", 6, p => map.Clamp(p, 10));
        var spots = ObjectivePlaces.Spots(exit, null, "c-1/taps", 6, p => map.Clamp(p, 10));

        sites.Should().HaveCount(6).And.OnlyContain(s => map.Clamp(s, 10) == s);
        sites[0].Should().Be(new Vector2(690, 204));
        spots.Should().Equal(sites);
        ObjectivePlaces.AreSpaced(sites).Should().BeTrue();
    }

    [Test]
    public void SitesAndSpots_StandOnTheGroundOfTheirPlaces()
    {
        Vector2[] places = [new(500, 0), new(505, 0), new(540, 0)];

        ObjectivePlaces.Sites(places, Vector2.Zero, "c-1/depots", 2, p => p + new Vector2(0, 30), nearPlayer: true)
            .Should().Equal(new Vector2(500, 30), new Vector2(540, 30));
        ObjectivePlaces.Spots([new Vector2(300, 0)], null, "c-1/taps", 3, p => p + new Vector2(0, 30))
            .Should().Equal(ObjectivePlaces.Spots([new Vector2(300, 0)], null, "c-1/taps", 3, AsIs).Select(p => p + new Vector2(0, 30)));
    }

    [Test]
    public void Sites_AreReportedWhereTheGroundHasNoRoomForThem()
    {
        var sites = ObjectivePlaces.Sites([new Vector2(300, 0)], null, "c-1/depots", 3, p => new Vector2(300, Math.Clamp(p.Y, 0, 12)));

        sites.Should().HaveCount(3);
        ObjectivePlaces.AreSpaced(sites).Should().BeFalse();
    }

    [Test]
    public void Destroy_CountsTheTargetsAndCompletesOnceEveryFieldedOneIsDestroyed()
    {
        var check = Destroy();

        check.Update(new ObjectiveInput(1, null));
        check.Update(Tally(new TargetTally(0, 0)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Assassinate the foreman", Progress = 0, Quota = 0 });

        check.Update(Tally(new TargetTally(2, 1)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 1, Quota = 2 });

        check.Update(Tally(new TargetTally(2, 2)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 2, Quota = 2 });
    }

    [Test]
    public void Destroy_FailsOnceATargetEscapes_OrWhenTheTargetsCantBeFielded()
    {
        var escaped = Destroy();
        var unfieldable = Destroy();

        escaped.Update(Tally(new TargetTally(2, 1, Escaped: 1)));
        unfieldable.Update(Tally(new TargetTally(0, 0, Unfieldable: true)));

        escaped.State.Should().Be(ObjectiveCheckState.Failed);
        unfieldable.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void Destroy_StaysActiveWhileTheForceRuns_AndFailsWithItsCountOnceTheForceStops()
    {
        var check = Destroy();

        check.Update(Tally(new TargetTally(2, 1)));
        check.Update(Tally(new TargetTally(2, 1)));
        check.State.Should().Be(ObjectiveCheckState.Active);

        check.Update(Tally(new TargetTally(0, 0, Unfieldable: true)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Failed, Progress = 1, Quota = 2 });
    }

    private static ObjectiveCheck DestroyNeeding(int need) =>
        ObjectiveCheck.For(new ContractObjective("freight", "Stop the marked haulers", true, ObjectiveSpec.Destroy("marked") with { Need = need }));

    [Test]
    public void DestroyWithANeed_CompletesOnceAsManyAreDestroyed()
    {
        var check = DestroyNeeding(2);

        check.Update(Tally(new TargetTally(3, 1, Escaped: 1)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 1, Quota = 2 });

        check.Update(Tally(new TargetTally(3, 2, Escaped: 1)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 2, Quota = 2 });
    }

    [Test]
    public void DestroyWithANeed_ShowsNoMoreThanItNeeds()
    {
        var check = DestroyNeeding(2);

        check.Update(Tally(new TargetTally(3, 3)));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 2, Quota = 2 });
    }

    [Test]
    public void DestroyWithANeed_FailsOnceOnlyUnitsThatFailedToSpawnCouldReachIt()
    {
        var check = DestroyNeeding(2);

        check.Update(Tally(new TargetTally(3, 1, Missed: 1)));
        check.State.Should().Be(ObjectiveCheckState.Active);
        check.Update(Tally(new TargetTally(3, 1, Escaped: 1, Missed: 1, Coming: true)));
        check.State.Should().Be(ObjectiveCheckState.Active);

        check.Update(Tally(new TargetTally(3, 1, Escaped: 1, Missed: 1)));
        check.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void DestroyWithANeed_FailsOnceTooFewAreLeftAndNoMoreCanCome()
    {
        var check = DestroyNeeding(2);

        check.Update(Tally(new TargetTally(0, 0, Coming: true)));
        check.Update(Tally(new TargetTally(1, 0, Coming: true)));
        check.Update(Tally(new TargetTally(3, 1, Escaped: 2, Coming: true)));
        check.State.Should().Be(ObjectiveCheckState.Active);

        check.Update(Tally(new TargetTally(3, 1, Escaped: 2)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Failed, Progress = 1, Quota = 2 });
    }

    private static ObjectiveCheck Spare(int losses) =>
        ObjectiveCheck.For(new ContractObjective("plain", "Leave the plain haulers", false, ObjectiveSpec.Spare("plain", losses)));

    [Test]
    public void Spare_FailsOnceItsLossesAreReached()
    {
        var check = Spare(2);

        check.Update(new ObjectiveInput(1, null));
        check.Update(Tally(new TargetTally(3, 1)));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Progress = 2, Quota = 3 });

        check.Update(Tally(new TargetTally(3, 2)) with { MissionCompleted = true });
        check.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void Spare_CompletesWithTheMissionOnceItsUnitsWereFielded()
    {
        var check = Spare(1);
        var unfieldable = Spare(1);

        check.Update(Tally(new TargetTally(0, 0)) with { MissionCompleted = true });
        check.State.Should().Be(ObjectiveCheckState.Active);
        check.Update(Tally(new TargetTally(2, 0, Escaped: 1)) with { MissionCompleted = true });
        unfieldable.Update(Tally(new TargetTally(0, 0, Unfieldable: true)) with { MissionCompleted = true });

        check.State.Should().Be(ObjectiveCheckState.Completed);
        unfieldable.State.Should().Be(ObjectiveCheckState.Failed);
    }

    [Test]
    public void ReachWithSeconds_CountsOnlyInsideTheRadiusAndNotWhileContested()
    {
        var check = ObjectiveCheck.For(new ContractObjective("uplink", "Hold the uplink", true,
            ObjectiveSpec.Reach(ForcePlacement.Sectors, 30) with { Seconds = 90, Clear = true }));
        check.Should().BeEquivalentTo(new { Label = "Hold the uplink 1:30", Progress = 0, Quota = 90 });

        check.Update(new ObjectiveInput(40, 20));
        check.Update(new ObjectiveInput(40, 31));
        check.Update(new ObjectiveInput(40, 20) { Contested = true });

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Hold the uplink 0:50, contested", Progress = 40 });

        check.Update(new ObjectiveInput(50, 20));

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Label = "Hold the uplink 0:00", Progress = 90 });
    }

    [Test]
    public void ReachWithSeconds_RunsWithEnemiesInsideUnlessItHasToBeClear()
    {
        var check = ObjectiveCheck.For(new ContractObjective("uplink", "Hold the uplink", true, ObjectiveSpec.Reach(ForcePlacement.Sectors, 30) with { Seconds = 90 }));

        check.Update(new ObjectiveInput(40, 20) { Contested = true });

        check.Should().BeEquivalentTo(new { Label = "Hold the uplink 0:50", Progress = 40 });
    }

    [Test]
    public void Within_CountsDownAndFailsTheObjectiveOnceItRunsOut()
    {
        var check = ObjectiveCheck.For(new ContractObjective("out", "Get out", true, ObjectiveSpec.Reach(ForcePlacement.Sectors) with { Within = 120 }));
        check.Label.Should().Be("Get out 2:00");

        check.Update(new ObjectiveInput(119.5, 400));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Get out 0:01" });

        check.Update(new ObjectiveInput(0.5, 400));
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Failed, Label = "Get out 0:00" });
    }

    [Test]
    public void Within_CompletesOnTheLastFrameOfItsTime()
    {
        var check = ObjectiveCheck.For(new ContractObjective("mark", "Kill the mark", true, ObjectiveSpec.Destroy() with { Within = 60 }));

        check.Update(Tally(new TargetTally(1, 0)) with { DeltaSeconds = 59 });
        check.Update(Tally(new TargetTally(1, 1)) with { DeltaSeconds = 1 });

        check.State.Should().Be(ObjectiveCheckState.Completed);
    }

    private static WorkCheck Work(int sites, int seconds) => (WorkCheck)ObjectiveCheck.For(
        new ContractObjective("taps", "Cut the line", true, ObjectiveSpec.Work(ForcePlacement.Sectors, sites, seconds)));

    private static ObjectiveInput AtSpots(double seconds, params double?[] distances) => new(seconds, null) { SpotDistances = distances };

    [Test]
    public void Work_FinishesASpotWhileThePlayersUnitStaysAtItAndCompletesAfterTheLast()
    {
        var check = Work(2, 4);
        check.Should().BeEquivalentTo(new { Label = "Cut the line", Progress = 0, Quota = 2 });

        check.Update(AtSpots(1, 2, 200) with { WorkStarted = 0 });
        check.Update(AtSpots(2, 2, 200));
        check.Should().BeEquivalentTo(new { Label = "Cut the line 0:01", Progress = 0, Working = (int?)0 });

        check.Update(AtSpots(1, 200, 200));
        check.Should().BeEquivalentTo(new { Label = "Cut the line", Progress = 0, Working = (int?)null });

        check.Update(AtSpots(0, 2, 200) with { WorkStarted = 0 });
        check.Update(AtSpots(3, 2, 200));
        check.Should().BeEquivalentTo(new { Label = "Cut the line 0:01", Progress = 0 });
        check.Update(AtSpots(1, 2, 200) with { WorkStarted = 0 });
        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Active, Label = "Cut the line", Progress = 1 });
        check.IsDone(0).Should().BeTrue();

        check.Update(AtSpots(1, 2, 2) with { WorkStarted = 0 });
        check.Should().BeEquivalentTo(new { Progress = 1, Working = (int?)null });
        check.Update(AtSpots(4, 2, 2) with { WorkStarted = 1 });

        check.Should().BeEquivalentTo(new { State = ObjectiveCheckState.Completed, Progress = 2 });
    }

    [Test]
    public void Work_WithoutSecondsIsDoneAtOnce()
    {
        var check = Work(1, 0);

        check.Update(AtSpots(0.02, 2) with { WorkStarted = 0 });

        check.State.Should().Be(ObjectiveCheckState.Completed);
    }

    [Test]
    public void Work_ThatSearchesIsCompletedByOneSpotPickedFromTheSeed()
    {
        int SearchedUntilFound(string seed)
        {
            var check = ObjectiveCheck.For(new ContractObjective("caches", "Dig", true, ObjectiveSpec.Work(ForcePlacement.Sectors, 3, 4) with { Find = true }), seed);
            for (var spot = 0; spot < 3 && check.State == ObjectiveCheckState.Active; spot++)
                check.Update(AtSpots(4, 2, 2, 2) with { WorkStarted = spot });
            check.State.Should().Be(ObjectiveCheckState.Completed);
            check.Quota.Should().Be(3);
            return check.Progress;
        }

        var searched = Enumerable.Range(0, 40).Select(n => SearchedUntilFound($"c-{n}/caches")).ToList();

        searched.Distinct().Should().BeEquivalentTo([1, 2, 3]);
        SearchedUntilFound("c-1/caches").Should().Be(searched[1]);
    }

    [Test]
    public void WorkSpots_AreSeededDistinctPlacesKeptOffTakenOnes()
    {
        Vector2[] places = [new(0, 0), new(500, 0), new(0, 600), new(-700, 0), new(-700, 4)];

        var spots = ObjectivePlaces.Spots(places, new Vector2(10, 10), "c-1/taps", 3, AsIs, [new Vector2(500, 2)]);

        spots.Should().Equal(ObjectivePlaces.Spots(places, new Vector2(10, 10), "c-1/taps", 3, AsIs, [new Vector2(500, 2)]));
        spots.Should().HaveCount(3).And.BeSubsetOf(places).And.NotContain(new Vector2(500, 0));
        spots.SelectMany((s, i) => spots.Skip(i + 1).Select(o => Vector2.Distance(s, o))).Should().OnlyContain(d => d >= ObjectivePlaces.SiteSpacing / 2);
        ObjectivePlaces.Spots([new Vector2(300, 0)], null, "c-1/taps", 4, AsIs).Should().HaveCount(4).And.OnlyHaveUniqueItems();
    }

    [Test]
    public void PickPlace_IsSeededAndKeepsAwayFromThePlayersUnit()
    {
        Vector2[] places = [new(0, 0), new(500, 0), new(0, 600), new(-700, 0)];

        var picks = Enumerable.Range(0, 40).Select(n => ObjectivePlaces.Pick(places, new Vector2(10, 10), $"c-{n}/relay")).ToList();

        picks.Should().NotContain(0);
        picks.Distinct().Should().HaveCount(3);
        ObjectivePlaces.Pick(places, new Vector2(10, 10), "c-1/relay").Should().Be(picks[1]);
        ObjectivePlaces.Pick(places, null, "c-1/relay").Should().BeInRange(0, 3);
    }
}
