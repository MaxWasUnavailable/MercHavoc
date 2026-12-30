namespace MercHavoc.Common.Units;

/// <summary>The layers of what units can't drive through on a map.</summary>
public static class MapLayers
{
    /// <summary>Rocks, walls and buildings, which stop shots and sight too.</summary>
    public const int Terrain = 0;

    /// <summary>
    ///     Water: the game's layer <c>IgnoreProjectile</c>, which collides with both sides' units and is in no mask of its shots,
    ///     explosions and sight checks.
    /// </summary>
    public const int Water = 11;

    /// <summary>The game's layer <c>PathfindingObstacle</c>: its A* grids keep clear of what is on it, and nothing collides with it.</summary>
    public const int PathingObstacle = 21;

    /// <summary>The mask of what no unit can stand on.</summary>
    public const int Impassable = (1 << Terrain) | (1 << Water);
}
