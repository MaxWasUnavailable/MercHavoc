using UnityEngine;

namespace MercHavoc.Common.Units;

/// <summary>
///     Where the player's unit is. The vehicle moves as its body, the object with its <see cref="Rigidbody2D" />, which
///     <c>P_VehicleSpawner.OnPlayerSpawned</c> hands out and the game reads <c>GameData.PlayerPosition</c> from; the
///     vehicle's root, which holds <see cref="PlayerHealthHandler" />, stays at the spawn point. The scene is searched only
///     while no unit is known, and then once a frame: a search takes milliseconds on a large map.
/// </summary>
public static class PlayerUnit
{
    private static PlayerHealthHandler? _handler;
    private static Rigidbody2D? _body;
    private static int _searched = -1;

    /// <summary>The health handler of the player's unit, or null while none is spawned.</summary>
    public static PlayerHealthHandler? Handler()
    {
        if (_handler != null && _handler.gameObject.activeInHierarchy)
            return _handler;
        if (_searched == Time.frameCount)
            return null;
        _searched = Time.frameCount;
        _handler = Object.FindAnyObjectByType<PlayerHealthHandler>();
        _body = null;
        return _handler == null ? null : _handler;
    }

    /// <summary>The body of the player's unit, or null while none is spawned.</summary>
    public static Rigidbody2D? Body()
    {
        var handler = Handler();
        if (handler == null)
            return null;
        if (_body == null || !_body.gameObject.activeInHierarchy)
            _body = handler.GetComponentInChildren<Rigidbody2D>();
        return _body == null ? null : _body;
    }

    /// <summary>The current position of the player's unit, or null while none is spawned.</summary>
    public static Vector2? Position()
    {
        var body = Body();
        return body == null ? null : body.position;
    }
}
