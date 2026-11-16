using UnityEngine;

namespace MercHavoc.Common.Units;

/// <summary>
///     Where the player's unit is. The vehicle moves as its body, the object with its <see cref="Rigidbody2D" />, which
///     <c>P_VehicleSpawner.OnPlayerSpawned</c> hands out and the game reads <c>GameData.PlayerPosition</c> from; the
///     vehicle's root, which holds <see cref="PlayerHealthHandler" />, stays at the spawn point.
/// </summary>
public static class PlayerUnit
{
    /// <summary>The body of the player's unit, or null while none is spawned.</summary>
    public static Rigidbody2D? Body()
    {
        var handler = Object.FindAnyObjectByType<PlayerHealthHandler>();
        if (handler == null)
            return null;
        var body = handler.GetComponentInChildren<Rigidbody2D>();
        return body == null ? null : body;
    }

    /// <summary>The current position of the player's unit, or null while none is spawned.</summary>
    public static Vector2? Position()
    {
        var body = Body();
        return body == null ? null : body.position;
    }
}
