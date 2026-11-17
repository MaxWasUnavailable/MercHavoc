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
///     lets a running one spawn. The command repeats every step while it stays asked for, so a run of refused requests
///     counts as one wave.
/// </summary>
[HarmonyPatch(typeof(AICommandWaves), nameof(AICommandWaves.SetWaveCommand))]
[Feature(ForceDirector.FeatureName)]
internal static class AICommandWavesPatch
{
    private static AICommandWaves _refusing;

    [HarmonyPrefix]
    private static void SetWaveCommandPrefix(AICommandWaves __instance, ref bool canSpawnWaves)
    {
        try
        {
            if (!MercMode.State.IsActive || !ForceDirector.ReplacesMapSpawning)
                return;
            if (!canSpawnWaves)
            {
                if (_refusing == __instance)
                    _refusing = null;
                return;
            }
            if (_refusing != __instance)
            {
                _refusing = __instance;
                ForceDirector.CountRefusedWave();
            }
            canSpawnWaves = false;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check the contract force before a wave command; waves stay as the game sets them", e);
        }
    }
}
