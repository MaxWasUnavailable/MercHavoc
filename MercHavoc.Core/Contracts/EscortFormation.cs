using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     Where the escorts of a contract force's convoy keep station around its lead (<see cref="ForceOrder.Escort" />):
///     behind its left and right flanks and in its wake, a further ring of the same slots for every six escorts.
/// </summary>
public static class EscortFormation
{
    /// <summary>The distance between slots.</summary>
    public const float Spacing = 18f;

    /// <summary>The slots of a ring.</summary>
    public const int SlotCount = 6;

    // How far aside a station is, in parts of its slot's distance, best first.
    private static readonly float[] Aside = [1f, 0.5f, 0f];

    // Slots in the lead's frame: (ahead, to its left), in spacings.
    private static readonly Vector2[] Slots = [new(-1, 1), new(-1, -1), new(-2, 0), new(1, 1), new(1, -1), new(-3, 0)];

    /// <summary>
    ///     The station of escort <paramref name="index" /> (from 0) around the lead at <paramref name="lead" /> heading along
    ///     <paramref name="heading" /> (any length; the map's x axis when zero).
    /// </summary>
    public static Vector2 Slot(Vector2 lead, Vector2 heading, int index) => Station(lead, heading, index, 1f);

    /// <summary>
    ///     The stations escort <paramref name="index" /> can keep, best first: its <see cref="Slot" />, then places level with
    ///     it closer to the lead's line, for where there is no room aside.
    /// </summary>
    public static IEnumerable<Vector2> Stations(Vector2 lead, Vector2 heading, int index) =>
        Aside.Select(aside => Station(lead, heading, index, aside)).Distinct();

    private static Vector2 Station(Vector2 lead, Vector2 heading, int index, float aside)
    {
        var ahead = heading == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(heading);
        var left = new Vector2(-ahead.Y, ahead.X);
        var slot = Slots[index % SlotCount] * (1 + index / SlotCount);
        return lead + (ahead * slot.X + left * slot.Y * aside) * Spacing;
    }
}
