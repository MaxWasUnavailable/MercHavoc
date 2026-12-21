using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     Where the player aims: the `Pointer`-tagged object that the game's weapons and turrets take for the mouse, or a point
///     pinned in its place by the pathing bench or `ally aim`.
/// </summary>
internal static class PlayerAim
{
    private const string PointerTag = "Pointer";

    private static Transform? _pointer;
    private static Vector2? _pinned;

    /// <summary>The point the player aims at, or null with no pointer in the scene.</summary>
    public static Vector2? Point()
    {
        if (_pinned != null)
            return _pinned;
        if (_pointer == null)
        {
            var pointer = GameObject.FindGameObjectWithTag(PointerTag);
            if (pointer == null)
                return null;
            _pointer = pointer.transform;
        }

        return _pointer.position;
    }

    /// <summary>Pins the aim at <paramref name="point" />; null releases it.</summary>
    public static void Pin(Vector2? point) => _pinned = point;
}
