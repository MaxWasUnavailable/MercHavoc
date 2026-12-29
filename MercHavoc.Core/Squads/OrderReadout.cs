using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Squads;

/// <summary>The names of the orders and stances for the player.</summary>
public static class OrderReadout
{
    private static readonly IReadOnlyDictionary<(SquadOrder, SquadStance?), string> Lines = (
        from order in Enum.GetValues(typeof(SquadOrder)).Cast<SquadOrder>()
        from stance in Enum.GetValues(typeof(SquadStance)).Cast<SquadStance?>().Append(null)
        select (Key: (order, stance), Text: stance is { } named ? $"{Name(order)} · {Name(named)}" : Name(order))).ToDictionary(l => l.Key, l => l.Text);

    /// <summary>The order's name.</summary>
    public static string Name(SquadOrder order) => order switch
    {
        SquadOrder.TakePosition => "Take Position",
        SquadOrder.FocusFire => "Focus Fire",
        _ => order.ToString()
    };

    /// <summary>The stance's name.</summary>
    public static string Name(SquadStance stance) => stance.ToString();

    /// <summary>A unit's order and stance on one line; the order alone without a stance.</summary>
    public static string Line(SquadOrder order, SquadStance? stance) => Lines[(order, stance)];
}
