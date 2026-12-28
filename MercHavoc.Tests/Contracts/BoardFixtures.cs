using System;
using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Reputations;
using MercHavoc.Core.Worlds;
using MercHavoc.Tests.Worlds;

namespace MercHavoc.Tests.Contracts;

/// <summary>Contract boards, of offers from anywhere or as the shipped content posts them.</summary>
internal static class BoardFixtures
{
    private static readonly Lazy<World> World = new(WorldFixtures.Shipped);

    /// <summary>A board of <paramref name="count" /> offers from any distance.</summary>
    public static IReadOnlyList<Contract> GenerateBoard(this ContractGenerator generator, long seed, int count, Reputation reputation) =>
        generator.GenerateBoard(seed, new BoardRules([new BoardRing(count)], 7), reputation, _ => 0);

    /// <summary>The days from the sector <paramref name="from" /> of the shipped world to a template.</summary>
    public static Func<ContractTemplate, int> DaysFrom(string from) => t => World.Value.Days(World.Value.Sector(from)!, World.Value.SectorOf(t.Map, t.Layout)!);
}
