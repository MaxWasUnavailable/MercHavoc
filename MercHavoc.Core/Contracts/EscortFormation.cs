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

    // Slots in the lead's frame: (ahead, to its left), in spacings.
    private static readonly Vector2[] Slots = [new(-1, 1), new(-1, -1), new(-2, 0), new(1, 1), new(1, -1), new(-3, 0)];

    /// <summary>
    ///     The station of escort <paramref name="index" /> (from 0) around the lead at <paramref name="lead" /> heading along
    ///     <paramref name="heading" /> (any length; the map's x axis when zero).
    /// </summary>
    public static Vector2 Slot(Vector2 lead, Vector2 heading, int index)
    {
        var ahead = heading == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(heading);
        var left = new Vector2(-ahead.Y, ahead.X);
        var slot = Slots[index % Slots.Length] * (1 + index / Slots.Length);
        return lead + (ahead * slot.X + left * slot.Y) * Spacing;
    }
}
