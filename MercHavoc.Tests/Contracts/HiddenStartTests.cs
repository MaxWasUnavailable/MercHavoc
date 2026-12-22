using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class HiddenStartTests
{
    private const float Spacing = 15f;

    private static readonly IReadOnlyList<Vector2> Squad = [Vector2.Zero, new(10, 0)];
    private static readonly IReadOnlyList<Vector2> Sites = [new(25, 0), new(200, 0), new(-200, 0), new(0, 200)];
    private static readonly IReadOnlyList<Vector2> Ground = [new(60, 0), new(-120, 0), new(-150, 0)];

    [TestCase(1)]
    [TestCase(4)]
    public void Pick_GivesEachUnitAHiddenSpotRoundASiteAwayFromTheSquad(int units)
    {
        var spots = Pick(units, sees: (from, _) => from.X > 100)!;

        spots.Should().HaveCount(units).And.OnlyContain(s => s.X <= 100 && Vector2.Distance(s, new Vector2(-200, 0)) <= HiddenStart.Rings * Spacing);
        spots.SelectMany((a, i) => spots.Skip(i + 1).Select(b => Vector2.Distance(a, b))).Should().OnlyContain(d => d >= Spacing - 0.01f);
    }

    [Test]
    public void Pick_DrawsAmongTheHiddenSites()
    {
        Pick(1, random: _ => 0)!.Should().Equal(Sites[1]);
        Pick(1, random: n => n - 1)!.Should().Equal(Sites[3]);
        Start(1, random: n => n - 1)!.Value.Site.Should().Be(3);
    }

    [Test]
    public void Pick_LeavesOutSpotsASquadmateAloneSees()
    {
        Pick(1, sees: (from, to) => to == Squad[1] && from.X > 100)!.Should().Equal(Sites[2]);
    }

    [Test]
    public void Pick_LeavesOutSitesNearASquadmateAlone()
    {
        var spots = HiddenStart.Pick([new(200, 0), new(-200, 0)], [], [Vector2.Zero, new(100, 0)], 1, Spacing, _ => true, (_, _) => false, _ => 0)!;

        spots.Value.Site.Should().Be(1);
    }

    [Test]
    public void Pick_ChecksTheGroundOfFewSpotsWhenNoPlaceHasRoom()
    {
        var ground = Enumerable.Range(0, 400).Select(i => new Vector2(-200 - i, 0)).ToList();
        var asked = 0;

        HiddenStart.Pick(Sites, ground, Squad, 4, Spacing, _ => ++asked < 0, (_, _) => false, _ => 0).Should().BeNull();
        asked.Should().BeLessThanOrEqualTo((Sites.Count + HiddenStart.GroundTries) * (1 + HiddenStart.Rings * HiddenStart.Directions));

        asked = 0;
        HiddenStart.Pick(Sites, ground, Squad, 4, Spacing, _ => ++asked < 0, (_, _) => true, _ => 0).Should().BeNull();
        asked.Should().Be(0);
    }

    [Test]
    public void Pick_LeavesOutSpotsThatAreNotClear()
    {
        Pick(1, clear: spot => spot != Sites[1])!.Single().Should().NotBe(Sites[1]).And.Match<Vector2>(s => Vector2.Distance(s, Sites[1]) <= Spacing + 0.01f);
    }

    [Test]
    public void Pick_TakesTheGroundNearestTheSpawnDistanceWhenEverySiteIsInSight()
    {
        Pick(1, sees: (from, _) => Sites.Any(s => Vector2.Distance(s, from) <= HiddenStart.Rings * Spacing + 1f) && from != Ground[2])!.Should().Equal(Ground[2]);
        Start(1, sees: (from, _) => from != Ground[2])!.Value.Site.Should().BeNull();
    }

    [Test]
    public void Pick_IsNullWhenNoPlaceIsHidden()
    {
        Pick(1, sees: (_, _) => true).Should().BeNull();
    }

    private static IReadOnlyList<Vector2>? Pick(int units, Func<Vector2, bool>? clear = null, Func<Vector2, Vector2, bool>? sees = null,
        Func<int, int>? random = null) =>
        Start(units, clear, sees, random)?.Spots;

    private static HiddenSpots? Start(int units, Func<Vector2, bool>? clear = null, Func<Vector2, Vector2, bool>? sees = null,
        Func<int, int>? random = null) =>
        HiddenStart.Pick(Sites, Ground, Squad, units, Spacing, clear ?? (_ => true), sees ?? ((_, _) => false), random ?? (_ => 0));
}
