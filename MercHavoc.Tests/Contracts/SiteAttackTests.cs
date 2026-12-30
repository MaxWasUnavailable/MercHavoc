using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Tests.Forces;

namespace MercHavoc.Tests.Contracts;

public class SiteAttackTests
{
    private const string Battery =
        "{ \"id\": \"battery\", \"slots\": [ { \"role\": \"line\", \"tag\": \"gun\" }, { \"role\": \"line\", \"optional\": true } ] },";

    private static readonly Vector2 Site = new(400, 300);
    private static readonly Vector2 Player = new(430, 300);
    private static readonly IReadOnlyList<Vector2> Ground = new MapExtent(Vector2.Zero, new Vector2(800, 600)).Grid(20, 20);

    [Test]
    public void Spot_StandsWithinReachOfTheSiteAndOfAWalk()
    {
        var spot = GunLine.Spot(Ground, [Site], Player, [], _ => true, at => Vector2.Distance(at, Site) * 1.2f)!.Value;

        Vector2.Distance(spot, Site).Should().BeInRange(GunLine.MinRange, GunLine.MaxRange);
        Vector2.Distance(spot, Player).Should().BeGreaterThanOrEqualTo(GunLine.MinPlayerDistance);
    }

    [Test]
    public void Spot_KeepsItsRangeFromEverySiteAndItsDistanceFromTheOtherGuns()
    {
        var second = Site + new Vector2(0, 60);
        var first = GunLine.Spot(Ground, [Site, second], Player, [], _ => true, _ => 200)!.Value;

        var other = GunLine.Spot(Ground, [Site, second], Player, [first], _ => true, _ => 200)!.Value;

        new[] { first, other }.Should().OnlyContain(s => Vector2.Distance(s, Site) >= GunLine.MinRange && Vector2.Distance(s, second) >= GunLine.MinRange);
        Vector2.Distance(first, other).Should().BeGreaterThanOrEqualTo(GunLine.Spacing);
    }

    [Test]
    public void Spot_LeavesOutGroundThatIsBlockedCutOffOrALongWayRound()
    {
        bool Clear(Vector2 at) => at.Y >= Site.Y;
        float? Walk(Vector2 at) => at.X > Site.X ? null : at.Y > Site.Y + 80 ? GunLine.MaxWalk + 50 : 180;

        var spot = GunLine.Spot(Ground, [Site], Player, [], Clear, Walk)!.Value;

        spot.Y.Should().BeInRange(Site.Y, Site.Y + 80);
        spot.X.Should().BeLessThan(Site.X);
    }

    [Test]
    public void Spot_TakesTheShortestWalkWhenAllAreLong()
    {
        var spot = GunLine.Spot(Ground, [Site], Player, [], _ => true, at => GunLine.MaxWalk + at.X)!.Value;

        spot.X.Should().BeLessThan(Site.X);
        GunLine.Spot(Ground, [Site], Player, [], _ => true, _ => null).Should().BeNull();
        GunLine.Spot(Ground, [], Player, [], _ => true, _ => 1).Should().BeNull();
    }

    [Test]
    public void Fire_GivesTimeToSetUpThenAShellAtEveryInterval()
    {
        var fire = new GunFire(100);

        fire.Due(100 + GunFire.SetUpSeconds - 0.1).Should().BeFalse();
        fire.Due(100 + GunFire.SetUpSeconds).Should().BeTrue();
        fire.Due(100 + GunFire.SetUpSeconds + 1).Should().BeFalse();
        fire.Due(100 + GunFire.SetUpSeconds + GunFire.IntervalSeconds).Should().BeTrue();
    }

    [Test]
    public void Fire_LeavesAPlayerWhoSetsOutTimeToReachTheGuns()
    {
        const double wornWalker = 6;
        const double hold = 180;
        const double called = 20;

        var arrives = called + GunLine.MaxWalk / wornWalker;
        var shells = Math.Floor((arrives - called - GunFire.SetUpSeconds) / GunFire.IntervalSeconds) + 1;

        arrives.Should().BeLessThan(hold / 2);
        (shells * GunFire.SiteShare * 2).Should().BeLessThan(0.5, "two guns leave the site standing until then");
    }

    [Test]
    public void Pod_LandsBeyondTheTurretsClearOfTheSquadAndTheFixtures()
    {
        IReadOnlyList<Vector2> turrets = Enumerable.Range(0, 6).Select(i => SiteDrop.OnRing(Site, 36, i / 6f)).ToList();

        var spots = Enumerable.Range(0, 20).Select(i => SitePods.Spot([Site], turrets, [Player], i / 20f, _ => null)!.Value).ToList();

        spots.Should().OnlyContain(s => Vector2.Distance(s, Player) >= PodLanding.MinPlayerDistance &&
                                        Vector2.Distance(s, Site) >= 55 && Vector2.Distance(s, Site) <= 90 &&
                                        turrets.All(t => Vector2.Distance(t, s) >= SitePods.Layout.Spacing));
        spots.Distinct().Should().HaveCountGreaterThan(10);
        SitePods.Spot([Site], [], [Player], 0, _ => "off the map").Should().BeNull();
    }

    [Test]
    public void Pod_ComesDownOnAnotherSideThanTheAttackersBeforeIt()
    {
        var last = SiteDrop.OnRing(Site, 200, 0.9);

        var turns = Enumerable.Range(0, 11).Select(i => SitePods.Turn([Site], last, i / 10f)).ToList();

        turns.Should().OnlyContain(t => t > 0.149f && t < 0.651f);
        turns.Distinct().Should().HaveCount(11);
        SitePods.Turn([Site], null, 0.95f).Should().Be(0.95f);
    }

    [Test]
    public void Pod_LandsFartherOutRatherThanOnAnotherSide()
    {
        var spot = SitePods.Spot([Site], [], [], 0, at => Vector2.Distance(at, Site) < 60 && at.X > Site.X ? "blocked" : null)!.Value;

        Vector2.Distance(spot, SiteDrop.OnRing(Site, 70, 0)).Should().BeLessThan(0.1f);
    }

    [Test]
    public void Recipe_FieldsGunsAndPodsRoundTheSites()
    {
        var file = ForceRecipeFixtures.Parse(WithSiege("\"at\": \"aroundSites\", \"order\": \"shell\"", "\"at\": \"aroundSites\", \"entry\": \"pod\", \"order\": \"assault\""));

        file.Errors.Should().BeEmpty();
        var siege = file.Content!.Recipe("siege")!;
        siege.Reinforcements.Select(r => (r.Spawn.At.Kind, r.Spawn.Order, r.Spawn.Entry)).Should().Equal(
            (ForcePlacementKind.AroundSites, ForceOrder.Shell, ForceEntry.Ground), (ForcePlacementKind.AroundSites, ForceOrder.Assault, ForceEntry.Pod));
    }

    [TestCase("\"at\": \"waveArea\", \"order\": \"shell\"", "aroundSites")]
    [TestCase("\"at\": \"aroundSites\", \"order\": \"shell\", \"entry\": \"pod\"", "ground")]
    [TestCase("\"at\": \"aroundSites\", \"order\": \"assault\"", "pod")]
    public void Recipe_RefusesGunsElsewhereAndSquadsOnTheGroundRoundTheSites(string guns, string error) =>
        ForceRecipeFixtures.Parse(WithSiege(guns, "\"at\": \"waveArea\", \"order\": \"assault\"")).Errors.Should().Contain(e => e.Contains("'siege'") && e.Contains(error));

    [Test]
    public void Recipe_NeedsATemplateWithSites()
    {
        var recipes = WithSiege("\"at\": \"aroundSites\", \"order\": \"shell\"", "\"at\": \"waveArea\", \"order\": \"assault\"").Replace("[\"defence\"]", "[\"strike\"]");

        ForceRecipeFixtures.Parse(recipes).Errors.Should().Contain(e => e.Contains("'siege'") && e.Contains("sites to protect"));
    }

    [Test]
    public void Hostility_SendsNothingRoundTheSites() =>
        ForceRecipeFixtures.Parse(ForceRecipeFixtures.WithHostility.Replace("\"order\": \"assault\"", "\"at\": \"aroundSites\", \"entry\": \"pod\", \"order\": \"assault\""))
            .Errors.Should().Contain(e => e.Contains("hostility 1") && e.Contains("sites"));

    private static string WithSiege(string guns, string pods) => ForceRecipeFixtures.Json
        .Replace("\"squadPatterns\": [", "\"squadPatterns\": [ " + Battery)
        .Replace("\"recipes\": [", $$"""
            "recipes": [
                { "id": "siege", "label": "Siege", "missionTypes": ["defence"], "weight": 1, "payMultiplier": 1,
                  "start": [ { "pattern": "patrol", "share": 0.6, "order": "assault" } ],
                  "reinforcements": [
                    { "pattern": "battery", "share": 0.4, "when": { "afterSeconds": 20 }, {{guns}} },
                    { "pattern": "patrol", "share": 0.4, "when": { "afterSeconds": 60 }, {{pods}} } ] },
            """);
}
