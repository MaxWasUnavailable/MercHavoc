using System;
using AI.Commanding;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Keeps the map's waves off while a contract's force replaces its spawning (<see cref="ForceDirector.ReplacesMapSpawning" />):
///     <c>AICommand.SetWaveCommand</c> asks for waves every physics step once sectors are lost, and
///     <see cref="AICommandWaves.SetWaveCommand" /> with <c>canSpawnWaves</c> false neither starts <c>WaveRoutine</c> nor
///     lets a running one spawn.
/// </summary>
[HarmonyPatch(typeof(AICommandWaves), nameof(AICommandWaves.SetWaveCommand))]
[Feature(ForceDirector.FeatureName)]
internal static class AICommandWavesPatch
{
    [HarmonyPrefix]
    private static void SetWaveCommandPrefix(ref bool canSpawnWaves)
    {
        try
        {
            if (!canSpawnWaves || !MercMode.State.IsActive || !ForceDirector.ReplacesMapSpawning)
                return;
            ForceDirector.CountRefusedWave();
            canSpawnWaves = false;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check the contract force before a wave command; waves stay as the game sets them", e);
        }
    }
}
