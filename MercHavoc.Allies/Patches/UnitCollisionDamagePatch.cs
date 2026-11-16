using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies.Patches;

/// <summary>
///     Keeps collisions on the player's side harmless: a <see cref="UnitCollisionDamageHandler" /> damages whatever
///     <c>HitHandler</c> it bumps into when its own body is the heavier one, so a lancemate bumping into the player or
///     another lancemate while it keeps formation would take (or deal) collision damage. Collisions with anything else
///     keep the game's damage.
/// </summary>
[HarmonyPatch(typeof(UnitCollisionDamageHandler), nameof(UnitCollisionDamageHandler.OnCollisionEnter2D))]
[Feature(FeatureName)]
internal static class UnitCollisionDamagePatch
{
    /// <summary>The self-check feature of the friendly collision guard.</summary>
    public const string FeatureName = "Ally collisions";

    /// <summary>The collisions between the player's vehicle and allied units, or between allied units, ignored so far.</summary>
    internal static int Ignored { get; private set; }

    // Skipping prefix: both sides are units, so there is no destructible terrain for the collision to break either.
    [HarmonyPrefix]
    private static bool Prefix(UnitCollisionDamageHandler __instance, Collision2D collision)
    {
        try
        {
            var other = collision.collider;
            if (!AlliedUnits.Owns(__instance) && !AlliedUnits.Owns(other))
                return true;
            if (!AlliedUnits.IsPlayerSide(__instance) || !AlliedUnits.IsPlayerSide(other))
                return true;
            Ignored++;
            return false;
        }
        catch (Exception e)
        {
            AlliedUnits.Logger.Error("Could not check a collision with an allied unit", e);
            return true;
        }
    }
}
