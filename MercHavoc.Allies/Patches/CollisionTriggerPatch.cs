using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies.Patches;

/// <summary>
///     Keeps AI vehicles out of the mission triggers: a <see cref="CollisionTrigger" /> raises its player events for any
///     collider the physics matrix lets through, and the unit layers of both sides reach them. A trigger still fires for
///     the player while an AI vehicle is inside it.
/// </summary>
[HarmonyPatch(typeof(CollisionTrigger))]
[Feature(FeatureName)]
internal static class CollisionTriggerPatch
{
    /// <summary>The self-check feature of the mission trigger guard.</summary>
    public const string FeatureName = "AI vehicle mission triggers";

    /// <summary>The trigger callbacks ignored so far because an AI vehicle caused them.</summary>
    internal static int Ignored { get; private set; }

    // Skipping prefixes: the trigger's events stand for the player reaching a place, so an AI vehicle's collider raises none.
    [HarmonyPatch(nameof(CollisionTrigger.OnTriggerEnter2D))]
    [HarmonyPrefix]
    private static bool EnterPrefix(Collider2D other) => Admits(other);

    [HarmonyPatch(nameof(CollisionTrigger.OnTriggerStay2D))]
    [HarmonyPrefix]
    private static bool StayPrefix(Collider2D other) => Admits(other);

    [HarmonyPatch(nameof(CollisionTrigger.OnTriggerExit2D))]
    [HarmonyPrefix]
    private static bool ExitPrefix(Collider2D other) => Admits(other);

    private static bool Admits(Collider2D other)
    {
        try
        {
            if (!AiVehicles.Owns(other))
                return true;
            Ignored++;
            return false;
        }
        catch (Exception e)
        {
            AiVehicles.Logger.Error("Could not check a mission trigger contact", e);
            return true;
        }
    }
}
