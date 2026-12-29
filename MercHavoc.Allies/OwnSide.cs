using System.Collections.Generic;
using MercHavoc.Common.Gunnery;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     Whether a burst would hurt the side that fires it: its vehicles, the player's among them, and all else on its unit layer
///     that takes damage, such as an escorted unit, a turret or a site to protect. Wrecks have no hitboxes left there.
/// </summary>
internal static class OwnSide
{
    // The fastest anything drives into a burst, in units per second.
    private const float TopSpeed = 30f;

    private static readonly List<Collider2D> Hitboxes = [];

    /// <summary>True if something of <paramref name="side" /> stands in <paramref name="area" />, or drives into it before the shot goes off.</summary>
    public static bool IsIn(BurstArea area, UnitSide side)
    {
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = 1 << side.Layer(), useTriggers = true };
        Physics2D.OverlapCircle(AiSquads.Unity(area.Middle), area.Within(TopSpeed), filter, Hitboxes);
        foreach (var hitbox in Hitboxes)
        {
            var at = hitbox.ClosestPoint(AiSquads.Unity(area.Nearest(AiSquads.Numeric(hitbox.bounds.center))));
            var body = hitbox.attachedRigidbody;
            if (area.Reaches(AiSquads.Numeric(at), AiSquads.Numeric(body == null ? Vector2.zero : body.linearVelocity)) && hitbox.GetComponentInParent<HitHandler>() != null)
                return true;
        }

        return false;
    }
}
