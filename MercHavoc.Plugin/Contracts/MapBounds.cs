using Cinemachine;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>
///     The bounds of the loaded mission map: its camera's. The scene's A* graphs reach beyond them, and there is walkable
///     ground out there that the map's borders cut off.
/// </summary>
internal static class MapBounds
{
    private static CinemachineConfiner2D? _confiner;

    /// <summary>The map's bounds, or null when the scene has none.</summary>
    public static Rect? Current
    {
        get
        {
            if (_confiner == null)
                _confiner = Object.FindAnyObjectByType<CinemachineConfiner2D>();
            if (_confiner == null || _confiner.m_BoundingShape2D == null)
                return null;
            var bounds = _confiner.m_BoundingShape2D.bounds;
            return new Rect(bounds.min, bounds.size);
        }
    }

    /// <summary>True when <paramref name="spot" /> lies on the map, or its bounds are unknown.</summary>
    public static bool Contains(Vector2 spot) => Current is not { } map || map.Contains(spot);

    /// <summary>The point nearest <paramref name="spot" /> that lies on the map, <paramref name="margin" /> or more from its edge.</summary>
    public static Vector2 Clamp(Vector2 spot, float margin) =>
        Current is not { } map
            ? spot
            : new Vector2(Mathf.Clamp(spot.x, map.xMin + margin, map.xMax - margin), Mathf.Clamp(spot.y, map.yMin + margin, map.yMax - margin));
}
