using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies.Patches;

/// <summary>
///     Keeps collisions within a side harmless where an AI vehicle is involved: a <see cref="UnitCollisionDamageHandler" />
///     damages whatever <c>HitHandler</c> it bumps into when its own body is the heavier one, so a squadmate bumping into
///     the player or another squadmate while it keeps formation, or an enemy-side vehicle running into the units of its
///     own side, would take (or deal) collision damage. Collisions with the other side keep the game's damage.
/// </summary>
[HarmonyPatch(typeof(UnitCollisionDamageHandler), nameof(UnitCollisionDamageHandler.OnCollisionEnter2D))]
[Feature(FeatureName)]
internal static class FriendlyCollisionPatch
{
    /// <summary>The self-check feature of the friendly collision guard.</summary>
    public const string FeatureName = "Friendly collisions";

    /// <summary>The collisions within a side involving an AI vehicle ignored so far.</summary>
    internal static int Ignored { get; private set; }

    // Skipping prefix: both sides are units, so there is no destructible terrain for the collision to break either.
    [HarmonyPrefix]
    private static bool Prefix(UnitCollisionDamageHandler __instance, Collision2D collision)
    {
        try
        {
            var other = collision.collider;
            if (!AiVehicles.Owns(__instance) && !AiVehicles.Owns(other))
                return true;
            var side = AiVehicles.SideOf(__instance);
            if (side == null || side != AiVehicles.SideOf(other))
                return true;
            Ignored++;
            return false;
        }
        catch (Exception e)
        {
            AiVehicles.Logger.Error("Could not check a collision with an AI vehicle", e);
            return true;
        }
    }
}
