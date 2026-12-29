using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Contracts;

/// <summary>A contract on the board as seen from where the outfit stands.</summary>
/// <param name="Contract">The contract.</param>
/// <param name="TravelDays">The days to the sector it is played in; 0 within the outfit's own.</param>
/// <param name="Travelled">The days of the trip to it that have passed; 0 for one that isn't accepted.</param>
public sealed record BoardOffer(Contract Contract, int TravelDays, int Travelled = 0)
{
    private const double PayStep = 50;

    /// <summary>The days to go, the way there and the work.</summary>
    public int Days => TravelDays + Contract.Days;

    /// <summary>Its pay for each of its <see cref="Days" /> and those <see cref="Travelled" />, to the nearest 50 Scrip.</summary>
    public int PayPerDay => (int)(Math.Round(Contract.Pay / (double)(Days + Travelled) / PayStep, MidpointRounding.AwayFromZero) * PayStep);

    /// <summary>The day it is done when the outfit sets out on <paramref name="today" />.</summary>
    public CalendarDate DoneOn(CalendarDate today) => today.AddDays(Days);

    /// <summary>
    ///     The <paramref name="offers" /> in <paramref name="order" />: the highest pay, the lowest difficulty or the shortest
    ///     way first. Equal ones go by their pay, then as they stand.
    /// </summary>
    public static IReadOnlyList<BoardOffer> Sorted(IEnumerable<BoardOffer> offers, OfferOrder order) =>
        offers.OrderBy(offer => order switch
        {
            OfferOrder.Difficulty => offer.Contract.Difficulty,
            OfferOrder.Distance => offer.TravelDays,
            _ => 0
        }).ThenByDescending(offer => offer.Contract.Pay).ToList();
}

/// <summary>What the board's offers are sorted by.</summary>
public enum OfferOrder
{
    /// <summary>The highest pay first.</summary>
    Pay,

    /// <summary>The lowest difficulty first.</summary>
    Difficulty,

    /// <summary>The shortest way first.</summary>
    Distance
}
