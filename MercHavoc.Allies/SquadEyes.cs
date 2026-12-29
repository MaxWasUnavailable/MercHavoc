using System.Collections.Generic;
using Combat;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Units;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Allies;

/// <summary>
///     The eyes of a squad (Common's <see cref="SquadSight" />): the player's screen, the player's vehicle and the vehicles that
///     follow the squad's leader, each as far as its detection radius.
/// </summary>
internal sealed class SquadEyes
{
    /// <summary>How often a squad looks, in seconds.</summary>
    public const float LookInterval = 0.25f;

    private readonly SquadSight _sight = new((from, to) => MarkedOpponent.IsClear(AiSquads.Unity(from), AiSquads.Unity(to)));
    private readonly HashSet<Collider2D> _checked = [];

    /// <summary>Looks from where the squad that follows <paramref name="leader" /> and the player's screen are now.</summary>
    public void Open(Transform? leader)
    {
        _sight.Clear();
        var camera = Camera.main;
        if (camera != null)
            _sight.Screen = (AiSquads.Numeric(camera.transform.position), new Numerics.Vector2(camera.orthographicSize * camera.aspect, camera.orthographicSize));
        if (PlayerUnit.Position() is { } player)
            _sight.Add(AiSquads.Numeric(player), AiTuning.Default.DetectionRadius);
        var vehicles = AiVehicles.All;
        for (var i = 0; i < vehicles.Count; i++)
            if (vehicles[i] is { Side: UnitSide.Player, IsDestroyed: false, IsStoodDown: false } vehicle && vehicle.Leader == leader)
                _sight.Add(AiSquads.Numeric(vehicle.Position), vehicle.Tuning.DetectionRadius);
    }

    /// <summary>True if the squad has the place <paramref name="at" /> in sight.</summary>
    public bool Sees(Numerics.Vector2 at) => _sight.Sees(at);

    /// <summary>Fills <paramref name="into" /> with the hitboxes of the opponents the squad has in sight and where they are.</summary>
    public void Opponents(List<(Collider2D Opponent, Numerics.Vector2 At)> into)
    {
        into.Clear();
        _checked.Clear();
        var layer = 1 << UnitSide.Player.OpposingLayer();
        if (_sight.Screen is var (middle, half))
            Add(Physics2D.OverlapAreaAll(AiSquads.Unity(middle - half), AiSquads.Unity(middle + half), layer));
        foreach (var (from, radius) in _sight.Eyes)
            Add(Physics2D.OverlapCircleAll(AiSquads.Unity(from), radius, layer));

        void Add(Collider2D[] hitboxes)
        {
            foreach (var hitbox in hitboxes)
            {
                if (!_checked.Add(hitbox) || hitbox.GetComponentInParent<HitHandler>() == null || AiVehicles.IsUnnoticed(hitbox.gameObject))
                    continue;
                var at = AiSquads.Numeric(hitbox.bounds.center);
                if (Sees(at))
                    into.Add((hitbox, at));
            }
        }
    }
}
