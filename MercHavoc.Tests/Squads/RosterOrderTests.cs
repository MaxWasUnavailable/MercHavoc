using System.Linq;
using FluentAssertions;
using MercHavoc.Core.Squads;
using MercHavoc.Core.Units;

namespace MercHavoc.Tests.Squads;

public class RosterOrderTests
{
    private static readonly UnitInstance[] Units =
    [
        new(3, "Anvil", "mech", 0.5, UnitLoadout.Empty),
        new(1, "Creaker", "mech", 1, UnitLoadout.Empty),
        new(2, "bulwark", "car", 0.8, UnitLoadout.Empty)
    ];

    [TestCase(RosterSort.Number, new[] { 1, 2, 3 })]
    [TestCase(RosterSort.Name, new[] { 3, 2, 1 })]
    [TestCase(RosterSort.Condition, new[] { 1, 2, 3 })]
    [TestCase(RosterSort.Threat, new[] { 2, 3, 1 })]
    public void Sort_OrdersTheRoster(RosterSort sort, int[] order) =>
        RosterOrder.Sort(Units, sort, unit => unit.Id == 1 ? null : unit.Id == 2 ? 5 : 2).Select(u => u.Id).Should().Equal(order);
}
