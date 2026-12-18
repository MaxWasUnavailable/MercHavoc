using System;
using System.Collections.Generic;
using AI.Units;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Allies.Patches;

/// <summary>
///     Keeps the game's unit detectors from noticing AI vehicles that go unnoticed (<see cref="AiVehicle.Unnoticed" />):
///     what a detector found by sight, by line of sight, by its trigger, after a hit or by an alert waits in its buffers
///     until <see cref="UnitDetector.UpdateTargetDetection" /> passes it to the unit's brain and alerter, so their objects
///     are taken out of the buffers first.
/// </summary>
[HarmonyPatch(typeof(UnitDetector), nameof(UnitDetector.UpdateTargetDetection))]
[Feature(FeatureName)]
[RequiresMember(typeof(UnitDetector), nameof(UnitDetector._detectionBuffer))]
[RequiresMember(typeof(UnitDetector), nameof(UnitDetector._alertBuffer))]
internal static class UnitDetectorPatch
{
    /// <summary>The self-check feature of unnoticed AI vehicles.</summary>
    public const string FeatureName = "Unnoticed AI vehicles";

    private static readonly Predicate<GameObject> Unnoticed = AiVehicles.IsUnnoticed;

    /// <summary>The detections and alerts passed over so far.</summary>
    internal static int Passed { get; private set; }

    [HarmonyPrefix]
    private static void Prefix(UnitDetector __instance)
    {
        if (!AiVehicles.AnyUnnoticed)
            return;
        try
        {
            Passed += Remove(__instance._detectionBuffer) + Remove(__instance._alertBuffer);
        }
        catch (Exception e)
        {
            AiVehicles.Logger.Error("Could not pass over unnoticed AI vehicles in a unit detector", e);
        }
    }

    private static int Remove(List<GameObject> buffer) => buffer.Count == 0 ? 0 : buffer.RemoveAll(Unnoticed);
}
