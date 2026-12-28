namespace MercHavoc.Common.Orders;

/// <summary>What an AI vehicle does; every <see cref="UnitOrder" /> comes down to one of them.</summary>
public enum AiOrder
{
    /// <summary>Keep near the leader, firing on opponents in reach.</summary>
    Follow,

    /// <summary>Close in on the nearest known opponent, or follow the leader while there is none.</summary>
    Engage,

    /// <summary>Stay where the order was given, firing on opponents in reach.</summary>
    Hold
}
