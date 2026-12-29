using FluentAssertions;
using MercHavoc.Allies;
using MercHavoc.Common.Orders;

namespace MercHavoc.Tests.Orders;

public class AiConductTests
{
    private static readonly AiSituation Situation = new(1f, true, 10f, [new AiWeapon(80f, 5f)]);
    private static readonly Contact Near = new(true, true, 40f, false);

    private readonly StandardBehaviour _behaviour = StandardBehaviour.Instance;

    [Test]
    public void WithoutAStance_TheVehicleActsAsItsBehaviourDecidesAndByItsTuning([Values] AiOrder order)
    {
        var driving = new DrivingBehaviour { Speed = 0.5f };
        var conduct = new AiConduct();

        conduct.Decide(_behaviour, order, Situation, Near, 1f, 0f);
        (conduct.Drive, conduct.Footing).Should().Be((order, Footing.Ordered));
        conduct.Tuning(_behaviour).Should().BeSameAs(_behaviour.Tuning);

        conduct.Decide(driving, order, Situation, Near, 0.2f, 1f);
        (conduct.Drive, conduct.Footing).Should().Be((AiOrder.Follow, Footing.Ordered));
        conduct.Tuning(driving).Should().BeSameAs(driving.Tuning);
    }

    [Test]
    public void GivingTheStanceItHas_LeavesAFallBackGoing()
    {
        var conduct = FallingBack();

        conduct.Stance = Stance.Evasive;
        conduct.Decide(_behaviour, AiOrder.Follow, Situation, Near, 0.5f, 2f);

        conduct.Footing.Should().Be(Footing.FallBack);
    }

    [Test]
    public void GivingAnotherStance_EndsAFallBack()
    {
        var conduct = FallingBack();

        conduct.Stance = Stance.Defensive;
        conduct.Stance = Stance.Evasive;
        conduct.Decide(_behaviour, AiOrder.Follow, Situation, Near, 0.5f, 2f);

        conduct.Footing.Should().Be(Footing.Cover);
    }

    private AiConduct FallingBack()
    {
        var conduct = new AiConduct { Stance = Stance.Evasive };
        conduct.Decide(_behaviour, AiOrder.Follow, Situation, Near, 1f, 0f);
        conduct.Decide(_behaviour, AiOrder.Follow, Situation, Near, 0.5f, 1f);
        conduct.Footing.Should().Be(Footing.FallBack);
        return conduct;
    }
}
