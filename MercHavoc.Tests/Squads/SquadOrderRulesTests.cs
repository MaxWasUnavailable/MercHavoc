using System;
using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class SquadOrderRulesTests
{
    private static readonly SquadOrder[] Every = Enum.GetValues<SquadOrder>();

    // Orders to the whole squad where everything an order can need is at the spot, all of them carried out.
    private static readonly OrderSituation Anything = new(Addressee.All) { Enemy = true, Ward = true, Ground = true, CarriedOut = Every };

    [Test]
    public void Allows_EveryOrderAndStanceToTheSquadWithWhatTheyNeedAtTheSpot()
    {
        Allowed(Anything).Should().Equal(Every);
        Allows(Anything, SquadStance.Evasive).Should().BeTrue();
    }

    [Test]
    public void Allows_OnlyOrdersWhoseTargetIsAtTheSpot()
    {
        Allowed(Anything with { Enemy = false }).Should().NotContain([SquadOrder.Flank, SquadOrder.FocusFire]).And.HaveCount(5);
        Allowed(Anything with { Ward = false }).Should().NotContain(SquadOrder.Guard).And.HaveCount(6);
        Allowed(Anything with { Ground = false }).Should().NotContain(SquadOrder.TakePosition).And.HaveCount(6);
    }

    [Test]
    public void Allows_ShapesOnlyToSeveralUnitsOnGroundTheyCanStandOn([Values] SquadShape shape)
    {
        var item = WheelItem.Of(shape);

        SquadOrderRules.Allows(item, Anything).Should().BeFalse();
        SquadOrderRules.Allows(item, Anything with { Several = true }).Should().BeTrue();
        SquadOrderRules.Allows(item, Anything with { Several = true, Ground = false }).Should().BeFalse();
    }

    [Test]
    public void Allows_OnlyOrdersUnitsCarryOut()
    {
        Allowed(new OrderSituation(Addressee.All) { Enemy = true, Ward = true, Ground = true }).Should().BeEquivalentTo(SquadOrderRules.CarriedOut);
        Allowed(Anything with { CarriedOut = [SquadOrder.Hold] }).Should().Equal(SquadOrder.Hold);
    }

    [TestCase(SquadOrder.Flank)]
    [TestCase(SquadOrder.FocusFire)]
    [TestCase(SquadOrder.Guard)]
    public void UnitsCarryOut(SquadOrder order) => SquadOrderRules.CarriedOut.Should().Contain(order);

    [Test]
    public void Allows_FollowAndHoldAloneToTheEscort_AndNothingWhileItIsStranded()
    {
        var escort = Anything with { Addressed = Addressee.Escort };

        Allowed(escort).Should().Equal(SquadOrder.Follow, SquadOrder.Hold);
        Allows(escort, SquadStance.Aggressive).Should().BeFalse();
        Allowed(escort with { EscortStranded = true }).Should().BeEmpty();
    }

    [Test]
    public void Picked_GivesTheStance_OrClearsItWhenAllHaveIt()
    {
        const SquadStance evasive = SquadStance.Evasive;

        SquadOrderRules.Picked(evasive, [null]).Should().Be(evasive);
        SquadOrderRules.Picked(evasive, [evasive]).Should().BeNull();
        SquadOrderRules.Picked(evasive, [evasive, evasive]).Should().BeNull();
        SquadOrderRules.Picked(evasive, [evasive, null]).Should().Be(evasive);
        SquadOrderRules.Picked(evasive, [evasive, SquadStance.Defensive]).Should().Be(evasive);
    }

    [Test]
    public void Line_NamesTheOrderWithItsStance()
    {
        OrderReadout.Line(SquadOrder.TakePosition, SquadStance.Defensive).Should().Be("Take Position · Defensive");
        OrderReadout.Line(SquadOrder.Follow, null).Should().Be("Follow");
    }

    private static SquadOrder[] Allowed(OrderSituation situation) => Every.Where(o => SquadOrderRules.Allows(WheelItem.Of(o), situation)).ToArray();

    private static bool Allows(OrderSituation situation, SquadStance stance) => SquadOrderRules.Allows(WheelItem.Of(stance), situation);
}
