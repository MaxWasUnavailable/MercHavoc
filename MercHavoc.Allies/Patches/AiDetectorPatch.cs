using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies.Patches;

/// <summary>
///     Keeps the game's commanding detectors (<see cref="AI_Detector" />, whose sightings put the enemy commander on the
///     spot) from noticing AI vehicles that go unnoticed (<see cref="AiVehicle.Unnoticed" />).
/// </summary>
[HarmonyPatch(typeof(AI_Detector))]
[Feature(UnitDetectorPatch.FeatureName)]
internal static class AiDetectorPatch
{
    /// <summary>The sightings and alerts passed over so far.</summary>
    internal static int Passed { get; private set; }

    // Skipping prefixes: an unnoticed vehicle is neither spotted nor answered when alerted to.
    [HarmonyPatch(nameof(AI_Detector.CheckTargetSpotted))]
    [HarmonyPrefix]
    private static bool SpottedPrefix(GameObject target) => Notices(target);

    [HarmonyPatch(nameof(AI_Detector.HandleAlertTarget))]
    [HarmonyPrefix]
    private static bool AlertPrefix(GameObject targetObject) => Notices(targetObject);

    private static bool Notices(GameObject target)
    {
        try
        {
            if (!AiVehicles.IsUnnoticed(target))
                return true;
            Passed++;
            return false;
        }
        catch (Exception e)
        {
            AiVehicles.Logger.Error("Could not check an AI detector's target", e);
            return true;
        }
    }
}
