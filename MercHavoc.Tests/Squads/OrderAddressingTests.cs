using System.Collections.Generic;
using FluentAssertions;
using MercHavoc.Core.Squads;

namespace MercHavoc.Tests.Squads;

public class OrderAddressingTests
{
    private static readonly int[] Squad = [4, 7];

    [Test]
    public void Next_CyclesFromAllThroughEachSquadmateToTheEscortAndBack()
    {
        var addressee = Addressee.All;
        var seen = new List<Addressee>();
        for (var i = 0; i < 4; i++)
            seen.Add(addressee = OrderAddressing.Next(addressee, Squad, true));

        seen.Should().Equal(Addressee.Squadmate(4), Addressee.Squadmate(7), Addressee.Escort, Addressee.All);
    }

    [Test]
    public void Next_LeavesOutTheEscortWhileNoneOfItsUnitsIsOnItsWay()
    {
        OrderAddressing.Next(Addressee.Squadmate(7), Squad, false).Should().Be(Addressee.All);
    }

    [Test]
    public void Resolve_FallsBackToAll_WhenTheAddresseeCanNoLongerTakeOrders()
    {
        OrderAddressing.Resolve(Addressee.Squadmate(5), Squad, true).Should().Be(Addressee.All);
        OrderAddressing.Resolve(Addressee.Escort, Squad, false).Should().Be(Addressee.All);
        OrderAddressing.Resolve(Addressee.Escort, Squad, true).Should().Be(Addressee.Escort);
    }

    [Test]
    public void Resolve_AddressesTheEscort_WhenNoSquadmateStands()
    {
        OrderAddressing.Resolve(Addressee.All, [], true).Should().Be(Addressee.Escort);
        OrderAddressing.Next(Addressee.Escort, [], true).Should().Be(Addressee.Escort);
    }

    [Test]
    public void TakesOrder_LetsTheEscortFollowAndHoldOnly()
    {
        Addressee.Escort.TakesOrder(SquadOrder.Follow).Should().BeTrue();
        Addressee.Escort.TakesOrder(SquadOrder.Hold).Should().BeTrue();
        Addressee.Escort.TakesOrder(SquadOrder.Engage).Should().BeFalse();
        Addressee.All.TakesOrder(SquadOrder.Engage).Should().BeTrue();
    }

    [Test]
    public void TakesStance_LeavesOutTheEscort()
    {
        Addressee.All.TakesStance.Should().BeTrue();
        Addressee.Squadmate(4).TakesStance.Should().BeTrue();
        Addressee.Escort.TakesStance.Should().BeFalse();
    }

    [Test]
    public void TakesOrder_LetsAStrandedEscortTakeNone()
    {
        Addressee.Escort.TakesOrder(SquadOrder.Follow, escortStranded: true).Should().BeFalse();
        Addressee.Escort.TakesOrder(SquadOrder.Hold, escortStranded: true).Should().BeFalse();
        Addressee.All.TakesOrder(SquadOrder.Hold, escortStranded: true).Should().BeTrue();
        Addressee.Squadmate(4).TakesOrder(SquadOrder.Follow, escortStranded: true).Should().BeTrue();
    }
}
