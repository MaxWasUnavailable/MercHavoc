using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class SpawnSitesTests
{
    private static readonly Vector2 Player = Vector2.Zero;

    private static readonly IReadOnlyList<SpawnSite> Sites =
    [
        new(0, new Vector2(100, 0)),
        new(0, new Vector2(300, 0)),
        new(1, new Vector2(0, 400)),
        new(1, new Vector2(0, 500)),
        new(2, new Vector2(-600, 0))
    ];

    [Test]
    public void Nearest_IsTheSiteNearestTheAnchorAwayFromThePlayer()
    {
        SpawnSites.Nearest(Sites, Player, new Vector2(120, 0)).Should().Be(1);
        SpawnSites.Nearest(Sites, Player, Player).Should().Be(1);
    }

    [Test]
    public void Nearest_CountsASiteAwayFrom175UnitsOfThePlayer()
    {
        IReadOnlyList<SpawnSite> edge = [new(0, new Vector2(174.9f, 0)), new(1, new Vector2(0, 175)), new(2, new Vector2(-400, 0))];

        SpawnSites.Nearest(edge, Player, new Vector2(174.9f, 0)).Should().Be(1);
    }

    [Test]
    public void Nearest_IsTheSiteFarthestFromThePlayerWhenNoneIsAway()
    {
        IReadOnlyList<SpawnSite> close = [new(0, new Vector2(50, 0)), new(1, new Vector2(150, 0))];

        SpawnSites.Nearest(close, Player, new Vector2(40, 0)).Should().Be(1);
    }

    [Test]
    public void Spread_PicksAmongTheSitesOfTheLeastLoadedGroupAwayFromThePlayer()
    {
        var load = new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 1 };

        SpawnSites.Spread(Sites, Player, load, _ => 0).Should().Be(1, "site 0 is within reach of the player");
        SpawnSites.Spread(Sites, Player, new Dictionary<int, int> { [0] = 2, [1] = 1, [2] = 1 }, n => n - 1).Should().Be(4);
        SpawnSites.Spread(Sites, Player, new Dictionary<int, int> { [0] = 2, [2] = 1 }, n => 0).Should().Be(2, "a group without load has none");
    }

    [Test]
    public void Spread_IsTheSiteFarthestFromThePlayerWhenNoneIsAway()
    {
        IReadOnlyList<SpawnSite> close = [new(0, new Vector2(50, 0)), new(1, new Vector2(0, -150))];

        SpawnSites.Spread(close, Player, new Dictionary<int, int>(), _ => 0).Should().Be(1);
    }

    [Test]
    public void Spread_LetsAssaultingSquadsEnterNearerThePlayer()
    {
        IReadOnlyList<SpawnSite> sides = [new(0, new Vector2(130, 0)), new(1, new Vector2(-400, 0))];
        var load = new Dictionary<int, int> { [1] = 1 };

        SpawnSites.Spread(sides, Player, load, _ => 0).Should().Be(1);
        SpawnSites.Spread(sides, Player, load, _ => 0, playerDistance: SpawnSites.MinAssaultPlayerDistance).Should().Be(0);
    }

    [Test]
    public void Spread_KeepsClearOfTheGuardedSites()
    {
        IReadOnlyList<Vector2> guarded = [new(0, 450)];

        SpawnSites.Spread(Sites, Player, new Dictionary<int, int>(), _ => 0, guarded).Should().Be(1, "the sites of group 1 lie within reach of the guarded site");
        SpawnSites.Nearest(Sites, Player, new Vector2(0, 450), guarded).Should().Be(1);
    }

    [Test]
    public void Spread_KeepsTheHoldsOfASiteClearOfTheGuardedSites()
    {
        IReadOnlyList<SpawnSite> holding = [new(0, new Vector2(400, 0), [new Vector2(0, 300)]), new(1, new Vector2(-400, 0))];

        SpawnSites.Spread(holding, Player, new Dictionary<int, int>(), _ => 0, [new Vector2(0, 350)]).Should().Be(1);
    }

    [Test]
    public void Spread_IgnoresTheHoldsWhenNoSiteKeepsThemClear()
    {
        IReadOnlyList<SpawnSite> holding = [new(0, new Vector2(100, 400), [new Vector2(0, 300)]), new(1, new Vector2(-400, 0), [new Vector2(0, 300)])];

        SpawnSites.Spread(holding, Player, new Dictionary<int, int>(), _ => 0, [new Vector2(0, 350)]).Should().Be(1);
    }

    [Test]
    public void Spread_IsTheSiteFarthestFromTheGuardedSitesWhenNoneKeepsClear()
    {
        IReadOnlyList<SpawnSite> close = [new(0, new Vector2(200, 0)), new(1, new Vector2(300, 0)), new(2, new Vector2(100, 0))];

        SpawnSites.Spread(close, Player, new Dictionary<int, int>(), _ => 0, [new Vector2(280, 100)]).Should().Be(0,
            "site 2 is nearer the player than the game allows, and site 0 is the farthest of the others from the guarded site");
    }
}
