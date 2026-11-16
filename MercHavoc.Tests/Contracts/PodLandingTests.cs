using System.Linq;
using System.Numerics;
using FluentAssertions;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Tests.Contracts;

public class PodLandingTests
{
    private static readonly Vector2 Player = Vector2.Zero;

    [Test]
    public void Candidates_StartAtTheAnchor_AndWidenAwayFromIt()
    {
        var anchor = new Vector2(200, 0);

        var spots = PodLanding.Candidates(anchor, Player, 0.3f);

        spots[0].Should().Be(anchor);
        spots.Select(s => System.Math.Round(Vector2.Distance(s, anchor))).Should().BeInAscendingOrder().And.OnlyContain(d => d <= PodLanding.Reach);
        spots.Should().HaveCount(1 + PodLanding.Rings * PodLanding.Directions);
    }

    [Test]
    public void Candidates_TurnTheRingsByAFractionOfTheCircle()
    {
        var anchor = new Vector2(200, 0);

        var spot = PodLanding.Candidates(anchor, Player, 0.25f)[1];

        (spot - anchor).X.Should().BeApproximately(0f, 0.01f);
        (spot - anchor).Y.Should().BeApproximately(PodLanding.Step, 0.01f);
    }

    [Test]
    public void Candidates_KeepClearOfThePlayer()
    {
        var spots = PodLanding.Candidates(Player, Player, 0f);

        spots.Should().NotBeEmpty().And.OnlyContain(s => Vector2.Distance(s, Player) >= PodLanding.MinPlayerDistance);
        Vector2.Distance(spots[0], Player).Should().BeInRange(PodLanding.MinPlayerDistance, PodLanding.MinPlayerDistance + PodLanding.Step);
    }
}
