using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class SiteDefenceTests
{
    private static readonly IReadOnlyList<Vector2> Sites = [new(0, 0), new(20, 0), new(10, 17)];

    [TestCase(1, 2)]
    [TestCase(5, 4)]
    [TestCase(10, 6)]
    public void TurretCount_ScalesTheRangeFromDifficulty1To10(int difficulty, int turrets) =>
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 300, Turrets: new IntRange(2, 6)), difficulty).Should().Be(turrets);

    [Test]
    public void TurretCount_ScalesWithTheTimeHeld()
    {
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 600, Turrets: new IntRange(2, 6)), 1).Should().Be(4);
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 150, Turrets: new IntRange(2, 6)), 1).Should().Be(1);
        SiteTurrets.Count(new ProtectTerms(3, UntilCleared: true, Turrets: new IntRange(2, 6)), 1).Should().Be(2, "a hold without seconds counts as the reference hold");
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 3000, Turrets: new IntRange(6, 6)), 1).Should().Be(SiteTurrets.MaxTurrets);
    }

    [Test]
    public void TurretCount_IsNoneWithoutTurrets() =>
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 300), 10).Should().Be(0);

    [Test]
    public void TurretSpots_RingTheSites_ApartFromEachOtherAndClearOfWhatToAvoid()
    {
        var avoid = new Vector2(10, -40);

        var spots = SiteTurrets.Spots(Sites, 4, 0f, [avoid], 25f, _ => true);

        spots.Should().HaveCount(4);
        spots.Should().OnlyContain(s => Sites.All(site => Vector2.Distance(s, site) >= SiteTurrets.Spacing) && Vector2.Distance(s, avoid) >= 25f);
        spots.SelectMany(a => spots.Where(b => b != a), Vector2.Distance).Should().OnlyContain(d => d >= SiteTurrets.Spacing);
        var centre = (Sites[0] + Sites[1] + Sites[2]) / 3;
        spots.Should().OnlyContain(s => Vector2.Distance(s, centre) <= 12 + SiteTurrets.Ring * SiteTurrets.Rings);
    }

    [Test]
    public void TurretSpots_SkipUnusableSpots_AndReturnFewerWhenNoneIsLeft()
    {
        SiteTurrets.Spots(Sites, 3, 0f, [], 0f, s => s.X > 10).Should().HaveCount(3).And.OnlyContain(s => s.X > 10);
        SiteTurrets.Spots(Sites, 3, 0f, [], 0f, _ => false).Should().BeEmpty();
    }

    [Test]
    public void DropCandidates_RingTheSitesClearOfThem()
    {
        var spots = SiteDrop.Candidates(Sites, 0.5f);

        spots.Should().HaveCount(SiteDrop.Rings * SiteDrop.Directions);
        spots.Should().OnlyContain(s => Sites.All(site => Vector2.Distance(s, site) >= SiteDrop.Clearance));
        var centre = (Sites[0] + Sites[1] + Sites[2]) / 3;
        spots.Select(s => System.Math.Round(Vector2.Distance(s, centre), 2)).Should().BeInAscendingOrder();
        (spots[0] - centre).X.Should().BeLessThan(0, "the first ring starts half a circle round");
    }
}
