using System.Linq;
using Combat;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>The opponent the player fires at: the one nearest the point the player aims at while a weapon group is fired.</summary>
public static class PlayerFire
{
    // How near the point an opponent's hitbox is, how long after the last shot it stays the one, and how often it is looked for.
    private const float Near = 6f;
    private const float Memory = 3f;
    private const float LookInterval = 0.1f;

    private static Component? _opponent;
    private static float _firedAt = float.NegativeInfinity;
    private static float _nextLook;

    /// <summary>The opponent the player fires at, or fired at a moment ago; null for none.</summary>
    public static Component? Opponent => Time.time - _firedAt <= Memory && _opponent != null ? _opponent : null;

    internal static void Initialize() => PlayerInputController.OnShoot += _ =>
    {
        if (PlayerAim.Point() is { } aim)
            At(aim);
    };

    /// <summary>Takes note that the player fires at <paramref name="aim" />; a shot at nothing leaves the opponent as it is.</summary>
    public static void At(Vector2 aim)
    {
        if (Time.time < _nextLook && Time.time > _nextLook - LookInterval)
            return;
        _nextLook = Time.time + LookInterval;
        var hit = Physics2D.OverlapCircleAll(aim, Near, 1 << UnitSide.Player.OpposingLayer())
            .Where(hitbox => hitbox.GetComponentInParent<HitHandler>() != null && !AiVehicles.IsUnnoticed(hitbox.gameObject))
            .OrderBy(hitbox => (hitbox.ClosestPoint(aim) - aim).sqrMagnitude)
            .ThenBy(hitbox => ((Vector2)hitbox.bounds.center - aim).sqrMagnitude)
            .FirstOrDefault();
        if (hit == null)
            return;
        _opponent = Tactician.OpponentOf(hit);
        _firedAt = Time.time;
    }
}
