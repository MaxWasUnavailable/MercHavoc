using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class ObjectivePostsTests
{
    private static readonly Vector2 Objective = new(500, 0);

    [Test]
    public void Contest_IsTheNearestEnemyAndTheEnemiesWithinTheRadius()
    {
        var contest = ObjectiveContest.Of(Objective, [new Vector2(560, 0), new Vector2(500, 79), new Vector2(500, 81), new Vector2(0, 0)]);

        contest.Should().Be(new ObjectiveContest(60, 2));
        contest.Contested.Should().BeTrue();
    }

    [Test]
    public void Contest_HasNoNearestEnemyWithoutEnemies()
    {
        var contest = ObjectiveContest.Of(Objective, []);

        contest.Should().Be(new ObjectiveContest(null, 0));
        contest.Contested.Should().BeFalse();
    }

    [Test]
    public void Candidates_LieInTheBandAroundTheObjective_InnerRingFirst_ThenOnTheCloserRings()
    {
        var candidates = GuardPosts.Candidates(Objective, 0f, []);

        candidates.Chunk(12).Select(ring => ring.Select(c => System.Math.Round(Vector2.Distance(c, Objective), 2)).Distinct())
            .Should().BeEquivalentTo(new[] { new[] { 30.0 }, [45.0], [60.0], [20.0], [15.0] }, o => o.WithStrictOrdering());
        candidates[0].X.Should().BeApproximately(530, 0.01f);
        candidates[0].Y.Should().BeApproximately(0, 0.01f);
    }

    [Test]
    public void Post_IsTheFirstClearCandidateWithTheMostLinesToTheSpots()
    {
        Vector2[] spots = [new(0, 0), new(40, 0)];
        Vector2 blind = new(0, 30), one = new(0, 45), blocked = new(20, 30), both = new(20, 45), later = new(20, 60);
        int Lines(Vector2 from, Vector2 spot) => from.X == 20 ? 3 : from == one && spot == spots[0] ? 5 : 0;

        GuardPosts.Post([blind, one, blocked, both, later], spots, Lines, c => c != blocked).Should().Be(both);
        GuardPosts.Post([blind, one], spots, Lines, _ => true).Should().Be(one);
    }

    [Test]
    public void Post_WithoutALineToASpot_IsTheFirstClearCandidate()
    {
        Vector2[] candidates = [new(0, 30), new(0, 45)];

        GuardPosts.Post(candidates, [Vector2.Zero], (_, _) => 0, c => c.Y > 30).Should().Be(new Vector2(0, 45));
        GuardPosts.Post(candidates, [Vector2.Zero], (_, _) => 1, _ => false).Should().BeNull();
    }

    [Test]
    public void Candidates_KeepClearOfTheGuardedPlaces()
    {
        var site = new Vector2(500, -200);

        var candidates = GuardPosts.Candidates(Objective, 0.25f, [site]);

        candidates.Should().NotBeEmpty().And.OnlyContain(c => Vector2.Distance(c, site) >= 175);
        candidates[0].Y.Should().BeApproximately(30, 0.01f, "the first spot is a quarter turn round");
        GuardPosts.Candidates(Objective, 0f, [Objective]).Should().BeEmpty();
    }

    private static readonly Vector2[] Stranded = [new(505, 3), new(496, 6), new(500, -7)];

    [Test]
    public void Candidates_AroundStrandedUnits_LieOnTheStrandedRing_ClearOfThem()
    {
        var candidates = GuardPosts.Candidates(Objective, 0f, [], Stranded);

        candidates.Should().HaveCount(36, "there are no closer rings round stranded units");
        candidates.Should().OnlyContain(c => Vector2.Distance(c, Objective) >= GuardPosts.StrandedRing - 0.01f);
        candidates.Should().OnlyContain(c => Stranded.All(s => Vector2.Distance(c, s) >= GuardPosts.StrandedClearance));
    }

    [Test]
    public void Candidates_KeepOnlyTheClearanceFromStrandedUnitsFartherOff()
    {
        var unit = new Vector2(500, 140);

        var candidates = GuardPosts.Candidates(Objective, 0f, [], [unit]);

        candidates.Should().NotBeEmpty().And.OnlyContain(c => Vector2.Distance(c, Objective) <= GuardPosts.Outer + 0.01f, "the unit is outside the band");
        candidates.Should().OnlyContain(c => Vector2.Distance(c, unit) >= GuardPosts.StrandedClearance);
    }

    [Test]
    public void Clear_KeepsTheSiteDistanceFromGuardedPlacesAndTheStrandedRingFromStrandedUnits()
    {
        var site = new Vector2(0, 0);
        var unit = new Vector2(1000, 0);
        Vector2[] points = [new(174, 0), new(176, 0), new(1000, 179), new(1000, 181), new(600, 0)];

        GuardPosts.Clear(points, [site], [unit]).Should().Equal(new Vector2(176, 0), new Vector2(1000, 181), new Vector2(600, 0));
    }

    [Test]
    public void Holds_ALeadClearOfTheStrandedRing_HoldsWhereItIs()
    {
        var lead = new Vector2(500, 200);

        GuardPosts.Holds(lead, [], [], Stranded).Should().Equal(lead);
        GuardPosts.Holds(new Vector2(500, 190), [], [], Stranded).Should().Equal(new Vector2(500, 190));
        GuardPosts.Holds(Objective, [], [], []).Should().Equal(Objective);
    }

    [Test]
    public void Holds_ALeadPastTheClearanceButWithinTheStrandedRing_IsMovedOut()
    {
        var lead = new Vector2(500, 150);

        var spots = GuardPosts.Holds(lead, [], [], Stranded);

        spots.Should().NotBeEmpty().And.NotContain(lead).And.OnlyContain(s => Stranded.All(u => Vector2.Distance(s, u) >= 180));
    }

    [Test]
    public void Holds_ALeadWithinTheStrandedRing_TakesSpots180FromEveryUnit_NearestItFirst()
    {
        var lead = new Vector2(500, 95);

        var spots = GuardPosts.Holds(lead, [], [], Stranded);

        spots.Should().NotBeEmpty().And.OnlyContain(s => Stranded.All(u => Vector2.Distance(s, u) >= 180));
        spots.Select(s => Vector2.Distance(s, lead)).Should().BeInAscendingOrder();
        spots[0].Y.Should().BeGreaterThan(lead.Y, "the nearest spot lies on the far side of the lead from the units");
        Vector2.Distance(spots[0], lead).Should().BeLessThan(120);
    }

    [Test]
    public void Holds_ALeadWithinTheStrandedRing_KeepsClearOfGuardedPlaces_AndTakesTheClearDefendPointsLast()
    {
        var near = new Vector2(500, 150);
        var far = new Vector2(500, -600);
        var guardedOff = new Vector2(-600, 0);
        var site = new Vector2(500, 300);

        var spots = GuardPosts.Holds(new Vector2(500, 95), [near, far, guardedOff], [new Vector2(-650, 0), site], Stranded);

        spots.Should().NotBeEmpty().And.OnlyContain(s => Vector2.Distance(s, site) >= 175);
        spots[^1].Should().Be(far);
        spots.Should().NotContain(near).And.NotContain(guardedOff);
    }

    [Test]
    public void Route_GoesRoundStrandedUnits_OnEveryLeg()
    {
        var ring = GuardPosts.Candidates(Objective, 0f, [], Stranded).Take(GuardPosts.Directions).ToList();
        IReadOnlyList<Vector2> posts = [ring[0], ring[5], ring[6], ring[9]];

        var route = PatrolRoute.Through(posts, new Vector2(900, 0), Stranded);

        route.Points.Should().ContainInOrder(ring[0], ring[9], ring[6], ring[5]);
        var legs = route.Points.Select((p, i) => (From: p, To: route.Points[(i + 1) % route.Points.Count]));
        legs.Should().OnlyContain(l => Stranded.All(s => Distance(l.From, l.To, s) >= GuardPosts.StrandedClearance));
    }

    [Test]
    public void Route_CrossingStrandedUnits_GoesRoundThemByWaysOnTheRing()
    {
        IReadOnlyList<Vector2> posts = [new(500 + GuardPosts.StrandedRing, 0), new(500 - GuardPosts.StrandedRing, 0)];

        var route = PatrolRoute.Through(posts, new Vector2(900, 0), [Objective]);

        route.Points.Should().HaveCountGreaterThan(2);
        route.Points.Should().OnlyContain(p => System.Math.Abs(Vector2.Distance(p, Objective) - GuardPosts.StrandedRing) < 0.01f);
    }

    [Test]
    public void Route_RoundStrandedUnits_TakesTheShorterWay()
    {
        var angle = 100 * System.Math.PI / 180;
        Vector2 Post(double a) => Objective + GuardPosts.StrandedRing * new Vector2((float)System.Math.Cos(a), (float)System.Math.Sin(a));
        IReadOnlyList<Vector2> posts = [Post(angle), Post(-angle)];

        var route = PatrolRoute.Through(posts, new Vector2(0, 0), [Objective]);

        route.Points.Should().HaveCountGreaterThan(2).And.OnlyContain(p => p.X <= Objective.X + 0.01f, "the way over the near side, not round the far one");
    }

    [Test]
    public void Route_PassingStrandedUnitsWithinTheirWayDistance_GoesRoundThem()
    {
        var unit = new Vector2(500, 120);
        IReadOnlyList<Vector2> posts = [new(300, 0), new(700, 0)];

        var route = PatrolRoute.Through(posts, new Vector2(200, 0), [unit]);

        var legs = route.Points.Select((p, i) => (From: p, To: route.Points[(i + 1) % route.Points.Count]));
        legs.Should().OnlyContain(l => Distance(l.From, l.To, unit) >= 150f, "a leg 120 from the unit leaves a squad's units within 100 of it");
    }

    [Test]
    public void Route_CrossingFarApartStrandedGroups_GoesRoundEach()
    {
        Vector2[] stranded = [new(0, 0), new(8, 10), new(700, 20), new(706, 10)];
        IReadOnlyList<Vector2> posts = [new(-300, 0), new(1000, 0)];

        var route = PatrolRoute.Through(posts, new Vector2(-400, 0), stranded);

        var legs = route.Points.Select((p, i) => (From: p, To: route.Points[(i + 1) % route.Points.Count]));
        legs.Should().OnlyContain(l => stranded.All(s => Distance(l.From, l.To, s) >= GuardPosts.StrandedClearance));
    }

    [Test]
    public void Route_WithoutStrandedUnits_IsThePostsAlone()
    {
        IReadOnlyList<Vector2> posts = [new(650, 0), new(350, 0)];

        PatrolRoute.Through(posts, new Vector2(900, 0), []).Points.Should().Equal(posts);
    }

    // The distance from point to the segment from a to b.
    private static float Distance(Vector2 a, Vector2 b, Vector2 point)
    {
        var along = b - a;
        var t = along.LengthSquared() == 0 ? 0 : System.Math.Clamp(Vector2.Dot(point - a, along) / along.LengthSquared(), 0f, 1f);
        return Vector2.Distance(point, a + along * t);
    }

    [Test]
    public void CanEnter_KeepsTheGamesSpawnDistanceFromThePlayer()
    {
        GuardPosts.CanEnter(new Vector2(175, 0), Vector2.Zero).Should().BeTrue();
        GuardPosts.CanEnter(new Vector2(174.9f, 0), Vector2.Zero).Should().BeFalse();
        GuardPosts.CanEnter(new Vector2(10, 0), null).Should().BeTrue();
    }

    private static GuardSpot Bonus(string objective, float x) => new(objective, new Vector2(x, 0), false);

    private static GuardSpot Required(string objective, float x) => new(objective, new Vector2(x, 0), true);

    [Test]
    public void Anchors_GatherTheSpotsNearTheFirstOfEach()
    {
        var anchors = GuardPosts.Anchors([Bonus("sam", 0), Bonus("cargo", 40), Bonus("sam", 300), Bonus("sam", 100)]);

        anchors.Select(a => a.Position).Should().Equal(new Vector2(20, 0), new Vector2(300, 0), new Vector2(100, 0));
        anchors.Select(a => a.Objectives).Should().BeEquivalentTo(new[] { new[] { "sam", "cargo" }, ["sam"], ["sam"] }, o => o.WithStrictOrdering());
        anchors.Should().OnlyContain(a => !a.Required);
    }

    [Test]
    public void Anchors_StartAtTheRequiredSpots_AndLieAtTheirCentre()
    {
        var anchors = GuardPosts.Anchors([Bonus("sam", 0), Required("core", 50), Bonus("sam", 300)]);

        anchors.Select(a => (a.Position.X, a.Required)).Should().Equal((50, true), (300, false));
        anchors[0].Objectives.Should().Equal("core", "sam");
        anchors[0].Watched.Should().Equal(new Vector2(50, 0));
    }

    [Test]
    public void Least_SpreadsTheGuardsOverTheObjectivesFirst()
    {
        var anchors = GuardPosts.Anchors([Bonus("sam", 0), Bonus("sam", 300), Bonus("radar", 600)]);

        GuardPosts.Least(anchors, [0, 0, 0]).Should().Be(0);
        GuardPosts.Least(anchors, [1, 0, 0]).Should().Be(2, "the radar has no guard yet");
        GuardPosts.Least(anchors, [1, 0, 1]).Should().Be(1);
        GuardPosts.Least(anchors, [1, 1, 1]).Should().Be(2, "the radar's one guard is fewer than the two at the SAM sites");
    }

    [Test]
    public void Least_TakesEveryRequiredPlaceBeforeABonusOne()
    {
        var anchors = GuardPosts.Anchors([Bonus("sam", 0), Required("doors", 300), Required("doors", 600), Required("core", 900)]);

        var load = new int[anchors.Count];
        var taken = new List<string>();
        for (var guard = 0; guard < 4; guard++)
        {
            var pick = GuardPosts.Least(anchors, load);
            load[pick]++;
            taken.Add($"{anchors[pick].Objectives[0]} {anchors[pick].Position.X}");
        }

        taken.Should().Equal("doors 300", "core 900", "doors 600", "sam 0");
    }

    [Test]
    public void Route_VisitsThePostsNearestFirstFromTheStart()
    {
        IReadOnlyList<Vector2> posts = [new(0, 0), new(400, 0), new(100, 0), new(450, 200)];

        var route = PatrolRoute.Through(posts, new Vector2(380, 0));

        route.Points.Should().Equal(new Vector2(400, 0), new Vector2(450, 200), new Vector2(100, 0), new Vector2(0, 0));
        route.Current.Should().Be(new Vector2(400, 0));
    }

    [Test]
    public void Step_MovesOnAfterDwellingAtAPost_AndLoops()
    {
        var route = PatrolRoute.Through([new(0, 0), new(200, 0)], new Vector2(10, 0));

        route.Step(new Vector2(5, 0), 0, false).Should().Be(new Vector2(0, 0));
        route.Step(new Vector2(5, 0), PatrolRoute.DwellSeconds - 0.1, false).Should().Be(new Vector2(0, 0));
        route.Step(new Vector2(5, 0), PatrolRoute.DwellSeconds, false).Should().Be(new Vector2(200, 0));
        route.Step(new Vector2(190, 0), 60, false).Should().Be(new Vector2(200, 0));
        route.Step(new Vector2(190, 0), 60 + PatrolRoute.DwellSeconds, false).Should().Be(new Vector2(0, 0), "the route loops");
    }

    [Test]
    public void Step_CountsTheSquadThereWithin25Units()
    {
        var near = PatrolRoute.Through([new(0, 0), new(200, 0)], new Vector2(0, 0));
        var away = PatrolRoute.Through([new(0, 0), new(200, 0)], new Vector2(0, 0));

        near.Step(new Vector2(0, 24.9f), 0, false);
        near.Step(new Vector2(0, 24.9f), 8, false).Should().Be(new Vector2(200, 0));
        away.Step(new Vector2(0, 25.1f), 0, false);
        away.Step(new Vector2(0, 25.1f), 8, false).Should().Be(new Vector2(0, 0));
    }

    [Test]
    public void Step_MovesOnWhenStuckOnTheWay()
    {
        var route = PatrolRoute.Through([new(0, 0), new(300, 0)], new Vector2(0, 0));
        route.Step(new Vector2(0, 0), 0, false);
        route.Step(new Vector2(0, 0), PatrolRoute.DwellSeconds, false).Should().Be(new Vector2(300, 0));

        route.Step(new Vector2(100, 0), 20, false);
        route.Step(new Vector2(104, 0), 20 + PatrolRoute.StuckSeconds - 1, false).Should().Be(new Vector2(300, 0), "it got closer, but not by much");
        route.Step(new Vector2(150, 0), 20 + PatrolRoute.StuckSeconds + 10, false).Should().Be(new Vector2(300, 0), "progress resets the wait");
        route.Step(new Vector2(150, 0), 20 + 2 * PatrolRoute.StuckSeconds + 10, false).Should().Be(new Vector2(0, 0));
    }

    [Test]
    public void Route_GoesOnFromTheLastPostVisited()
    {
        var route = PatrolRoute.Through([new(-120, 0), new(100, 150), new(100, 0)], Vector2.Zero);

        route.Points.Should().Equal(new Vector2(100, 0), new Vector2(100, 150), new Vector2(-120, 0));
    }

    [Test]
    public void Step_CountsProgressOnlyWhen5UnitsCloser()
    {
        var route = PatrolRoute.Through([new(0, 0), new(300, 0)], Vector2.Zero);
        route.Step(Vector2.Zero, 0, false);
        route.Step(Vector2.Zero, PatrolRoute.DwellSeconds, false);
        route.Step(new Vector2(100, 0), 20, false);

        route.Step(new Vector2(104.9f, 0), 21, false);
        route.Step(new Vector2(104.9f, 0), 20 + PatrolRoute.StuckSeconds, false).Should().Be(Vector2.Zero, "4.9 units closer isn't progress");
    }

    [Test]
    public void Step_RestartsTheStuckWaitAfterAFightAwayFromThePost()
    {
        var route = PatrolRoute.Through([new(0, 0), new(300, 0)], Vector2.Zero);
        route.Step(Vector2.Zero, 0, false);
        route.Step(Vector2.Zero, PatrolRoute.DwellSeconds, false);
        route.Step(new Vector2(100, 0), 10, false);

        route.Step(new Vector2(100, 0), 10 + PatrolRoute.StuckSeconds + 5, true).Should().Be(new Vector2(300, 0));
        route.Step(new Vector2(100, 0), 10 + PatrolRoute.StuckSeconds + 6, false).Should().Be(new Vector2(300, 0));
    }

    [Test]
    public void Step_MeasuresProgressAfreshForEachPost()
    {
        var route = PatrolRoute.Through([new(0, 0), new(300, 0), new(900, 0)], Vector2.Zero);
        route.Step(Vector2.Zero, 0, false);
        route.Step(Vector2.Zero, PatrolRoute.DwellSeconds, false);
        route.Step(new Vector2(270, 0), 10, false);
        route.Step(new Vector2(270, 0), 10 + PatrolRoute.StuckSeconds, false).Should().Be(new Vector2(900, 0));

        route.Step(new Vector2(400, 0), 10 + PatrolRoute.StuckSeconds + 20, false);
        route.Step(new Vector2(420, 0), 10 + 2 * PatrolRoute.StuckSeconds + 5, false).Should().Be(new Vector2(900, 0), "500 and 480 from it are progress");
    }

    [Test]
    public void Step_HoldsItsPostWhileEngaged()
    {
        var route = PatrolRoute.Through([new(0, 0), new(300, 0)], new Vector2(0, 0));
        route.Step(new Vector2(0, 0), 0, false);

        route.Step(new Vector2(0, 0), 100, true).Should().Be(new Vector2(0, 0));
        route.Step(new Vector2(0, 0), 100 + PatrolRoute.DwellSeconds - 0.1, false).Should().Be(new Vector2(0, 0), "the dwell restarts after the fight");
        route.Step(new Vector2(0, 0), 100 + PatrolRoute.DwellSeconds, false).Should().Be(new Vector2(300, 0));
    }
}
