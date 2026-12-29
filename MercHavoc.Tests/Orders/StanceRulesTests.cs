using FluentAssertions;
using MercHavoc.Common.Orders;

namespace MercHavoc.Tests.Orders;

public class StanceRulesTests
{
    private const float Detection = 60f;
    private const float Search = 150f;
    private const float Distance = 36f;
    private static readonly Contact None = new(false, false, 0f, false);
    private static readonly Contact Near = new(true, true, 40f, false);
    private static readonly Contact HitHard = Near with { UnderHeavyFire = true };

    [Test]
    public void WithoutAStance_AnOrderIsCarriedOutAsItIs([Values] AiOrder order)
    {
        StanceRules.Of(order, null, HitHard, default).Should().Be(new Conduct(order, Footing.Ordered));
        StanceRules.SearchRadius(order, null, Detection, Search).Should().Be(order == AiOrder.Engage ? Search : Detection);
        StanceRules.EngageDistance(null, Distance, Detection, [12f, 150f]).Should().Be(Distance);
    }

    [TestCase(AiOrder.Follow, Stance.Aggressive, AiOrder.Engage, Footing.Ordered)]
    [TestCase(AiOrder.Follow, Stance.Defensive, AiOrder.Follow, Footing.Ordered)]
    [TestCase(AiOrder.Follow, Stance.Evasive, AiOrder.Follow, Footing.Cover)]
    [TestCase(AiOrder.Engage, Stance.Aggressive, AiOrder.Engage, Footing.Ordered)]
    [TestCase(AiOrder.Engage, Stance.Defensive, AiOrder.Engage, Footing.Line)]
    [TestCase(AiOrder.Engage, Stance.Evasive, AiOrder.Engage, Footing.StandOff)]
    [TestCase(AiOrder.Hold, Stance.Aggressive, AiOrder.Engage, Footing.Sortie)]
    [TestCase(AiOrder.Hold, Stance.Defensive, AiOrder.Hold, Footing.Ordered)]
    [TestCase(AiOrder.Hold, Stance.Evasive, AiOrder.Hold, Footing.Cover)]
    public void WithAnOpponentInSight_TheStanceSaysHowTheOrderIsCarriedOut(AiOrder order, Stance stance, AiOrder drive, Footing footing)
    {
        StanceRules.Of(order, stance, Near, default).Should().Be(new Conduct(drive, footing));
    }

    [Test]
    public void WithoutAnOpponent_FollowAndHoldKeepTheirPlace([Values(AiOrder.Follow, AiOrder.Hold)] AiOrder order, [Values] Stance stance)
    {
        StanceRules.Of(order, stance, None, default).Should().Be(new Conduct(order, Footing.Ordered));
    }

    [Test]
    public void AnAggressiveUnit_ChasesNoFurtherThanTheChaseDistanceFromItsPlace()
    {
        var chasing = new Conduct(AiOrder.Engage, Footing.Ordered);
        var beyond = Near with { FromPlace = StanceRules.ChaseDistance + 5f };

        StanceRules.Of(AiOrder.Follow, Stance.Aggressive, beyond, default).Drive.Should().Be(AiOrder.Follow);
        StanceRules.Of(AiOrder.Follow, Stance.Aggressive, beyond with { Seen = false }, chasing).Drive.Should().Be(AiOrder.Engage, "a chase goes on a little further");
        StanceRules.Of(AiOrder.Follow, Stance.Aggressive, beyond with { FromPlace = 80f }, chasing).Drive.Should().Be(AiOrder.Follow);
    }

    [Test]
    public void AnEvasiveUnit_KeepsItsCoverWhileItKnowsOfTheOpponent()
    {
        var lostSight = Near with { Seen = false };

        StanceRules.Of(AiOrder.Hold, Stance.Evasive, lostSight, default).Footing.Should().Be(Footing.Ordered);
        StanceRules.Of(AiOrder.Hold, Stance.Evasive, lostSight, new Conduct(AiOrder.Hold, Footing.Cover)).Footing.Should().Be(Footing.Cover);
    }

    [Test]
    public void OnlyAnEvasiveUnit_FallsBackWhenHitHard([Values] AiOrder order, [Values] Stance stance)
    {
        var footing = StanceRules.Of(order, stance, HitHard, default).Footing;

        (footing == Footing.FallBack).Should().Be(stance == Stance.Evasive);
    }

    [Test]
    public void ADefensiveUnit_LooksNoFurtherThanItSees()
    {
        StanceRules.SearchRadius(AiOrder.Engage, Stance.Defensive, Detection, Search).Should().Be(Detection);
        StanceRules.SearchRadius(AiOrder.Engage, Stance.Evasive, Detection, Search).Should().Be(Search);
    }

    [Test]
    public void EngageDistance_FollowsTheWeaponsOfTheStance()
    {
        float[] reaches = [54f, 150f];

        StanceRules.EngageDistance(Stance.Aggressive, Distance, Detection, reaches).Should().Be(Distance);
        StanceRules.EngageDistance(Stance.Defensive, Distance, Detection, reaches).Should().BeApproximately(45f, 0.01f, "all of its weapons reach there");
        StanceRules.EngageDistance(Stance.Evasive, Distance, Detection, reaches).Should().BeApproximately(48f, 0.01f, "that is as far as it sees safely");
        StanceRules.EngageDistance(Stance.Evasive, Distance, Detection, [40f]).Should().BeApproximately(34f, 0.01f, "its longest weapon reaches no further");
        StanceRules.EngageDistance(Stance.Evasive, Distance, Detection, []).Should().BeApproximately(48f, 0.01f);
    }
}
