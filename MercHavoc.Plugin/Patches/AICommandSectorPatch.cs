using System;
using AI.Commanding;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Switches the map's budget spawning off while a contract's force replaces it (<see cref="ForceDirector.ReplacesMapSpawning" />):
///     a sector's start (<c>InitSector</c> -> <c>SpawnMaxUnits</c>) and its <c>SpawnNewUnitRoutine</c> top-ups both spawn
///     through <see cref="AICommandSector.TrySpawnUnit" />.
/// </summary>
[HarmonyPatch(typeof(AICommandSector), nameof(AICommandSector.TrySpawnUnit))]
[Feature(ForceDirector.FeatureName)]
internal static class AICommandSectorPatch
{
    // Skipping prefix: the force director fields the contract's force in place of the sector's budget spawning, so the
    // sector spawns nothing and reports that it didn't.
    [HarmonyPrefix]
    private static bool TrySpawnUnitPrefix(ref bool __result)
    {
        try
        {
            if (!MercMode.State.IsActive || !ForceDirector.ReplacesMapSpawning)
                return true;
            ForceDirector.CountRefusedSpawn();
            __result = false;
            return false;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check the contract force before a sector spawn; the sector spawns", e);
            return true;
        }
    }
}
