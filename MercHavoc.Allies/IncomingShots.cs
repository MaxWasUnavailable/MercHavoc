using System.Collections.Generic;
using Combat;
using MercHavoc.Common.Piloting;
using MercHavoc.Common.Requirements;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     The slow shots in flight that can hit a side (<see cref="Dodge.Fastest" />), looked for in the scene at most every
///     <see cref="Interval" /> seconds, for all vehicles at once. Missiles that steer aren't among them: they follow a vehicle
///     that dodges.
/// </summary>
[Feature(AiVehicles.FeatureName)]
[RequiresMember(typeof(GrenadeProjectileHandler), nameof(GrenadeProjectileHandler._currentSpeed))]
[RequiresMember(typeof(GrenadeProjectileHandler), nameof(GrenadeProjectileHandler._hitLayers))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._currentSpeed))]
[RequiresMember(typeof(PlasmaProjectileHandler), nameof(PlasmaProjectileHandler._hitLayers))]
[RequiresMember(typeof(BasicProjectileHandler), nameof(BasicProjectileHandler._speed))]
[RequiresMember(typeof(BasicProjectileHandler), nameof(BasicProjectileHandler._hitLayers))]
internal static class IncomingShots
{
    private const float Interval = 0.1f;

    private static readonly List<IncomingShot> Player = [];
    private static readonly List<IncomingShot> Enemy = [];
    private static float _looked = float.NegativeInfinity;

    /// <summary>The slow shots that can hit the vehicles of <paramref name="side" />.</summary>
    public static IReadOnlyList<IncomingShot> At(UnitSide side)
    {
        if (Mathf.Abs(Time.time - _looked) >= Interval)
            Look();
        return side == UnitSide.Player ? Player : Enemy;
    }

    private static void Look()
    {
        _looked = Time.time;
        Player.Clear();
        Enemy.Clear();
        foreach (var grenade in Object.FindObjectsByType<GrenadeProjectileHandler>(FindObjectsSortMode.None))
            Add(grenade, grenade._currentSpeed, grenade._hitLayers);
        foreach (var bolt in Object.FindObjectsByType<PlasmaProjectileHandler>(FindObjectsSortMode.None))
            Add(bolt, bolt._currentSpeed, bolt._hitLayers);
        foreach (var round in Object.FindObjectsByType<BasicProjectileHandler>(FindObjectsSortMode.None))
            Add(round, round._speed, round._hitLayers);
    }

    private static void Add(Component shot, float speed, LayerMask hits)
    {
        if (speed is <= 0f or > Dodge.Fastest || shot.GetComponent<MissileGuidance>() != null || shot.GetComponent<PointerMissileGuidance>() != null)
            return;
        var at = new IncomingShot(AiSquads.Numeric(shot.transform.position), AiSquads.Numeric(shot.transform.right * speed));
        if ((hits & 1 << UnitSide.Player.Layer()) != 0)
            Player.Add(at);
        if ((hits & 1 << UnitSide.Enemy.Layer()) != 0)
            Enemy.Add(at);
    }
}
