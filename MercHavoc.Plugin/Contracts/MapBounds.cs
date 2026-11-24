using Cinemachine;
using MercHavoc.Core.Contracts;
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
    public static MapExtent? Current
    {
        get
        {
            if (_confiner == null)
                _confiner = Object.FindAnyObjectByType<CinemachineConfiner2D>();
            if (_confiner == null || _confiner.m_BoundingShape2D == null)
                return null;
            var bounds = _confiner.m_BoundingShape2D.bounds;
            return new MapExtent(ScenePlaces.ToVector(bounds.min), ScenePlaces.ToVector(bounds.max));
        }
    }

    /// <summary>True when <paramref name="spot" /> lies on the map, or its bounds are unknown.</summary>
    public static bool Contains(Vector2 spot) => Current is not { } map || map.Contains(ScenePlaces.ToVector(spot));
}
