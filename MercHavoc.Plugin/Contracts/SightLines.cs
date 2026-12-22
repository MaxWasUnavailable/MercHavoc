using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     Lines of sight on the loaded map. The map's walls and buildings (the default layer, which the game's
///     <c>UnitDetector</c> and AI vehicles don't see through) break them; units and triggers don't.
/// </summary>
internal static class SightLines
{
    private static readonly ContactFilter2D Walls = new() { useTriggers = false, useLayerMask = true, layerMask = 1 };
    private static readonly RaycastHit2D[] Hit = new RaycastHit2D[1];
    private static readonly List<RaycastHit2D> Hits = [];

    /// <summary>True when no wall stands on the line between the two points.</summary>
    public static bool Open(Vector2 from, Vector2 to) => Physics2D.Linecast(from, to, Walls, Hit) == 0;

    /// <summary>
    ///     True when any part of a unit <paramref name="radius" /> wide on either side at one point has a line to any part of
    ///     one as wide at the other.
    /// </summary>
    public static bool Open(Vector2 from, Vector2 to, float radius)
    {
        var side = Vector2.Perpendicular(to - from).normalized * radius;
        foreach (var start in new[] { from, from + side, from - side })
        foreach (var end in new[] { to, to + side, to - side })
            if (Open(start, end))
                return true;
        return false;
    }

    /// <summary>True when no wall stands on the line to <paramref name="spot" /> but those the spot itself stands in.</summary>
    public static bool Reaches(Vector2 from, Vector2 spot)
    {
        Physics2D.Linecast(from, spot, Walls, Hits);
        return Hits.All(hit => hit.collider.OverlapPoint(spot));
    }

    /// <summary>Where the player's unit and the squadmates still in the fight stand.</summary>
    public static IReadOnlyList<Vector2> PlayerSide()
    {
        var squadmates = AiVehicles.OnSide(UnitSide.Player).Where(v => !v.IsDestroyed && !v.IsStoodDown).Select(v => v.Position);
        return (PlayerUnit.Position() is { } player ? squadmates.Prepend(player) : squadmates).ToList();
    }
}
