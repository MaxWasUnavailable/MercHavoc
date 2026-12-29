using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Tests.Contracts;

public class BoardOfferTests
{
    private static readonly BoardOffer[] Offers = [Offer("a", 8500, 4, 1), Offer("b", 16250, 5, 2), Offer("c", 4200, 2, 0), Offer("d", 9000, 4, 1)];

    [Test]
    public void AnOffer_CountsTheWayAndTheWork()
    {
        var offer = Offers[1];

        offer.Days.Should().Be(6);
        offer.DoneOn(new CalendarDate(14)).Should().Be(new CalendarDate(20));
        offer.PayPerDay.Should().Be(2700);
        (offer with { TravelDays = 0, Travelled = 2 }).Should().BeEquivalentTo(new { Days = 4, PayPerDay = 2700 }, "the days on the way count as well");
    }

    [TestCase(OfferOrder.Pay, "b,d,a,c")]
    [TestCase(OfferOrder.Difficulty, "c,d,a,b")]
    [TestCase(OfferOrder.Distance, "c,d,a,b")]
    public void Sorted(OfferOrder order, string expected) =>
        string.Join(",", BoardOffer.Sorted(Offers, order).Select(o => o.Contract.Id)).Should().Be(expected);

    private static BoardOffer Offer(string id, int pay, int difficulty, int travel) =>
        new(ContractFixtures.Contract() with { Id = id, Pay = pay, Difficulty = difficulty, Days = 4 }, travel);
}
