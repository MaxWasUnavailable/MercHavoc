using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Squads;

/// <summary>An order the player gives.</summary>
public enum SquadOrder
{
    /// <summary>Follow the player's unit.</summary>
    Follow,

    /// <summary>Close in on opponents.</summary>
    Engage,

    /// <summary>Stay where they are.</summary>
    Hold,

    /// <summary>Take a spot and hold it, facing a way.</summary>
    TakePosition,

    /// <summary>Attack an enemy from the side.</summary>
    Flank,

    /// <summary>Attack one enemy before any other.</summary>
    FocusFire,

    /// <summary>Stay with an escorted unit or a site and screen it.</summary>
    Guard
}

/// <summary>The shape squadmates take a position in.</summary>
public enum SquadShape
{
    /// <summary>An arc round the spot.</summary>
    Arc,

    /// <summary>Side by side.</summary>
    Line,

    /// <summary>One in front, the others back to either side.</summary>
    Wedge,

    /// <summary>One behind another.</summary>
    Column
}

/// <summary>A stance the player gives squadmates.</summary>
public enum SquadStance
{
    /// <summary>Chase enemies and close in.</summary>
    Aggressive,

    /// <summary>Keep in place and return fire.</summary>
    Defensive,

    /// <summary>Fight from afar and fall back when hit hard.</summary>
    Evasive
}

/// <summary>Whom the player's orders go to: every squadmate, one squadmate, or the escorted units.</summary>
public readonly record struct Addressee
{
    /// <summary>Every squadmate still standing.</summary>
    public static Addressee All => default;

    /// <summary>The escorted units on their way.</summary>
    public static Addressee Escort => new() { IsEscort = true };

    /// <summary>The squadmate whose unit id this is, or null.</summary>
    public int? UnitId { get; private init; }

    /// <summary>True for the escorted units.</summary>
    public bool IsEscort { get; private init; }

    /// <summary>True for every squadmate.</summary>
    public bool IsAll => UnitId == null && !IsEscort;

    /// <summary>The squadmate <paramref name="unitId" /> alone.</summary>
    public static Addressee Squadmate(int unitId) => new() { UnitId = unitId };

    /// <summary>
    ///     True when <paramref name="order" /> applies to this addressee: squadmates take every order, the escorted units
    ///     follow and hold only, and take none while they are stranded (<paramref name="escortStranded" />).
    /// </summary>
    public bool TakesOrder(SquadOrder order, bool escortStranded = false) => !IsEscort || (!escortStranded && order is SquadOrder.Follow or SquadOrder.Hold);

    /// <summary>True when this addressee takes a stance: squadmates do, the escorted units don't.</summary>
    public bool TakesStance => !IsEscort;

    /// <inheritdoc />
    public override string ToString() => IsEscort ? "escort" : UnitId is { } id ? $"#{id}" : "all";
}

/// <summary>
///     Whom the squad keys address: "All", each squadmate still standing in deployment order, then the escorted units while
///     any of them is on its way, then "All" again. Without a squadmate standing, orders go to the escorted units.
/// </summary>
public static class OrderAddressing
{
    /// <summary>
    ///     Whom orders go to now, <paramref name="current" /> being addressed: the escorted units while none of
    ///     <paramref name="standing" /> (the squadmates' unit ids) stands and <paramref name="escortOnWay" />; else
    ///     <paramref name="current" /> while it can take orders, otherwise all.
    /// </summary>
    public static Addressee Resolve(Addressee current, IReadOnlyCollection<int> standing, bool escortOnWay)
    {
        if (escortOnWay && standing.Count == 0)
            return Addressee.Escort;
        if (current.IsEscort)
            return escortOnWay ? current : Addressee.All;
        return current.UnitId is { } id && !standing.Contains(id) ? Addressee.All : current;
    }

    /// <summary>
    ///     True while <paramref name="addressee" /> can take orders; false once orders to it would go to others
    ///     (<see cref="Resolve" />).
    /// </summary>
    public static bool Stands(Addressee addressee, IReadOnlyCollection<int> standing, bool escortOnWay) =>
        Resolve(addressee, standing, escortOnWay) == addressee;

    /// <summary>The addressee after <paramref name="current" /> in the cycle.</summary>
    public static Addressee Next(Addressee current, IReadOnlyList<int> standing, bool escortOnWay)
    {
        var cycle = new List<Addressee> { Addressee.All };
        cycle.AddRange(standing.Select(Addressee.Squadmate));
        if (escortOnWay)
            cycle.Add(Addressee.Escort);
        var index = cycle.IndexOf(Resolve(current, standing, escortOnWay));
        return Resolve(cycle[(index + 1) % cycle.Count], standing, escortOnWay);
    }
}
