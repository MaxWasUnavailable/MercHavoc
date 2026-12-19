using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class SiteDefenceTests
{
    // Three sites around a centre of (10, 5.67), the farthest 11.5 units from it.
    private static readonly IReadOnlyList<Vector2> Sites = [new(0, 0), new(20, 0), new(10, 17)];
    private static readonly Vector2 Centre = new(10, 17 / 3f);

    private static string? Anywhere(Vector2 _) => null;

    // The sites stand in a corner of the map, the squad dropped on the map side of them.
    private static string? InACorner(Vector2 spot) => spot.X > 20 || spot.Y > 15 ? "off the map" : null;
    private static readonly Vector2 CornerSquad = new(-20, -20);

    [TestCase(1, 2)]
    [TestCase(5, 4)]
    [TestCase(10, 6)]
    [TestCase(0, 2)]
    [TestCase(15, 6)]
    public void TurretCount_ScalesTheRangeFromDifficulty1To10(int difficulty, int turrets) =>
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 300, Turrets: new IntRange(2, 6)), difficulty).Should().Be(turrets);

    [Test]
    public void TurretCount_ScalesWithTheTimeHeld()
    {
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 600, Turrets: new IntRange(2, 6)), 1).Should().Be(4);
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 150, Turrets: new IntRange(2, 6)), 1).Should().Be(1);
        SiteTurrets.Count(new ProtectTerms(3, UntilCleared: true, Turrets: new IntRange(2, 6)), 1).Should().Be(2, "a hold without seconds counts as the reference hold");
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 3000, Turrets: new IntRange(6, 6)), 1).Should().Be(8);
    }

    [Test]
    public void TurretCount_RoundsHalvesUp() =>
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 750, Turrets: new IntRange(1, 1)), 1).Should().Be(3, "2.5 turrets round away from zero");

    [Test]
    public void TurretCount_IsNoneWithoutTurrets() =>
        SiteTurrets.Count(new ProtectTerms(3, Seconds: 300), 10).Should().Be(0);

    [Test]
    public void TurretSpots_RingTheSites_ApartFromEachOtherAndClearOfWhatToAvoid()
    {
        var avoid = new Vector2(10, -40);

        var spots = SiteTurrets.Spots(Sites, 4, 0f, [avoid], 25f, Anywhere).Spots;

        spots.Should().HaveCount(4);
        Vector2.Distance(spots[0], Centre).Should().BeApproximately(23.5f, 0.1f, "the first turret takes the innermost ring, 12 units beyond the farthest site");
        spots.Should().OnlyContain(s => Sites.All(site => Vector2.Distance(s, site) >= 10f) && Vector2.Distance(s, avoid) >= 25f);
        spots.SelectMany(a => spots.Where(b => b != a), Vector2.Distance).Should().OnlyContain(d => d >= 10f);
        spots.Should().OnlyContain(s => Vector2.Distance(s, Centre) <= 47.6f, "there are three rings 12 units apart");
    }

    [Test]
    public void TurretSpots_SkipUnusableSpots_AndReturnFewerWhenNoneIsLeft()
    {
        SiteTurrets.Spots(Sites, 3, 0f, [], 0f, s => s.X > 10 ? null : "off").Spots.Should().HaveCount(3).And.OnlyContain(s => s.X > 10);
        SiteTurrets.Spots(Sites, 3, 0f, [], 0f, _ => "off").Spots.Should().BeEmpty();
    }

    [Test]
    public void TurretSpots_ComeUpToHalfAsNearTheSquad_WhereTheRingsHaveNoRoomClearOfIt()
    {
        var placed = SiteTurrets.Spots(Sites, 8, 0f, [CornerSquad], 40f, InACorner);

        placed.Spots.Should().HaveCount(8);
        placed.Spots.Should().OnlyContain(s => Vector2.Distance(s, CornerSquad) >= 20f)
            .And.Contain(s => Vector2.Distance(s, CornerSquad) < 40f, "the rings have room for fewer than eight turrets 40 units from the squad");
        placed.Refused.Should().BeEmpty();
    }

    [Test]
    public void TurretSpots_CountWhyTheRingSpotsWereRefused_ForTurretsWithoutASpot()
    {
        var placed = SiteTurrets.Spots(Sites, 8, 0f, [CornerSquad], 80f, InACorner);

        placed.Spots.Should().HaveCountLessThan(8);
        var unplaced = 8 - placed.Spots.Count;
        placed.Refused.Values.Sum().Should().Be(unplaced * 72, "every ring spot of each turret without a spot was refused");
        placed.Refused.Keys.Should().Contain(["off the map", SiteFixtures.NearAvoided]);
        placed.DescribeRefused().Should().StartWith($"ring spots refused: {placed.Refused.Values.Max()} ");
        SiteTurrets.Spots(Sites, 3, 0f, [CornerSquad], 40f, Anywhere).Refused.Should().BeEmpty();
    }

    [TestCase(0f)]
    [TestCase(0.4f)]
    [TestCase(0.7f)]
    public void TurretSpots_KeepOffTheEscortsStop(float turn)
    {
        var stop = new Vector2(20, 20);
        IReadOnlyList<Vector2> depots = [new(40, 20), new(30, 37)];

        var spots = SiteTurrets.Spots(depots, 8, turn, [], 0f, Anywhere, stop).Spots;

        spots.Should().HaveCount(8).And.OnlyContain(s => Vector2.Distance(s, stop) >= 20f);
        SiteTurrets.Spots(depots, 8, turn, [], 0f, Anywhere).Spots.Should().Contain(s => Vector2.Distance(s, stop) < 20f);
    }

    [TestCase(1, 300, 0)]
    [TestCase(5, 300, 1)]
    [TestCase(10, 300, 2)]
    [TestCase(10, 600, 4)]
    [TestCase(10, 3000, 4)]
    public void ArtilleryCount_ScalesWithDifficultyAndTheTimeHeld(int difficulty, int seconds, int pieces) =>
        SiteArtillery.Count(new ProtectTerms(3, Seconds: seconds, Artillery: new IntRange(0, 2)), difficulty).Should().Be(pieces);

    [Test]
    public void ArtilleryCount_IsNoneWithoutArtillery() =>
        SiteArtillery.Count(new ProtectTerms(3, Seconds: 300, Turrets: new IntRange(2, 6)), 10).Should().Be(0);

    [Test]
    public void ArtillerySpots_StandBeyondTheTurrets_ApartFromThemAndClearOfWhatToAvoid()
    {
        var avoid = new Vector2(10, -50);
        var turrets = SiteTurrets.Spots(Sites, 4, 0f, [avoid], 40f, Anywhere).Spots;

        var spots = SiteArtillery.Spots(Sites, 3, 0f, turrets, [avoid], 40f, Anywhere).Spots;

        spots.Should().HaveCount(3);
        Vector2.Distance(spots[0], Centre).Should().BeApproximately(51.5f, 0.1f, "the first piece takes the innermost ring, 40 units beyond the farthest site");
        spots.Should().OnlyContain(s => Sites.All(site => Vector2.Distance(s, site) >= 40f) && Vector2.Distance(s, avoid) >= 40f);
        spots.Should().OnlyContain(s => turrets.All(t => Vector2.Distance(s, t) >= 20f));
        spots.SelectMany(a => spots.Where(b => b != a), Vector2.Distance).Should().OnlyContain(d => d >= 20f);
        spots.Should().OnlyContain(s => Vector2.Distance(s, Centre) <= 81.6f, "there are three rings 15 units apart");
    }

    [Test]
    public void ArtillerySpots_MoveOffATurretOnTheirSpot()
    {
        var innermost = new Vector2(Centre.X + 51.5f, Centre.Y);
        var free = SiteArtillery.Spots(Sites, 1, 0f, [], [], 0f, Anywhere).Spots.Should().ContainSingle().Subject;
        Vector2.Distance(free, innermost).Should().BeLessThan(0.1f, "without a turret the piece takes the innermost spot of its direction");

        var spot = SiteArtillery.Spots(Sites, 1, 0f, [innermost], [], 0f, Anywhere).Spots.Should().ContainSingle().Subject;

        Vector2.Distance(spot, innermost).Should().BeGreaterThanOrEqualTo(20f, "a piece keeps 20 units from the turrets");
    }

    [Test]
    public void ArtillerySpots_KeepPiecesApart_WhereOnlyANarrowStripIsUsable()
    {
        // Only the three spots nearest the right of the innermost ring (13.4 units apart) and a few on the outer rings are usable.
        var spots = SiteArtillery.Spots(Sites, 2, 0f, [], [], 0f, s => s.X > 58f ? null : "off").Spots;

        spots.Should().HaveCount(2);
        Vector2.Distance(spots[0], spots[1]).Should().BeGreaterThanOrEqualTo(20f, "pieces keep 20 units from each other");
    }

    [Test]
    public void DropCandidates_RingTheSitesClearOfThem()
    {
        var spots = SiteDrop.Candidates(Sites, 0.5f);

        spots.Should().HaveCount(36, "three rings of twelve spots");
        Vector2.Distance(spots[0], Centre).Should().BeApproximately(36.5f, 0.1f, "the first ring lies 25 units beyond the farthest site");
        Vector2.Distance(spots[^1], Centre).Should().BeApproximately(56.5f, 0.1f, "the rings are 10 units apart");
        spots.Should().OnlyContain(s => Sites.All(site => Vector2.Distance(s, site) >= 25f));
        spots.Select(s => System.Math.Round(Vector2.Distance(s, Centre), 2)).Should().BeInAscendingOrder();
        (spots[0] - Centre).X.Should().BeLessThan(0, "the first ring starts half a circle round");
    }
}
