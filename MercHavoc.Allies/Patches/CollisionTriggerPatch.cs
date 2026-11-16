using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies.Patches;

/// <summary>
///     Keeps allied units out of the mission triggers: a <see cref="CollisionTrigger" /> raises its player events for any
///     collider the physics matrix lets through, and allied units share the player's layer. A trigger still fires for
///     the player while an allied unit is inside it.
/// </summary>
[HarmonyPatch(typeof(CollisionTrigger))]
[Feature(FeatureName)]
internal static class CollisionTriggerPatch
{
    /// <summary>The self-check feature of the mission trigger guard.</summary>
    public const string FeatureName = "Ally mission triggers";

    /// <summary>The trigger callbacks ignored so far because an allied unit caused them.</summary>
    internal static int Ignored { get; private set; }

    // Skipping prefixes: the trigger's events stand for the player reaching a place, so an allied collider raises none.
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
            if (!AlliedUnits.Owns(other))
                return true;
            Ignored++;
            return false;
        }
        catch (Exception e)
        {
            AlliedUnits.Logger.Error("Could not check a mission trigger contact", e);
            return true;
        }
    }
}
