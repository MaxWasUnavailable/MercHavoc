using System;
using AI.Commanding;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using UnityEngine;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Records the enemies spawned in a contract's mission, so <see cref="PreplacedEnemies" /> tells them from the map's
///     pre-placed ones: <see cref="SectorSpawnPoint.Spawn" /> instantiates every group of the map's sectors
///     (<c>AICommandSector.TrySpawnUnit</c>) and waves (<c>WaveSpawnArea</c>), and the contract's force copies that
///     spawn at a spawn point.
/// </summary>
[HarmonyPatch(typeof(SectorSpawnPoint), nameof(SectorSpawnPoint.Spawn))]
[Feature(PreplacedEnemies.FeatureName)]
internal static class SectorSpawnPointPatch
{
    [HarmonyPostfix]
    private static void SpawnPostfix(GameObject __result)
    {
        try
        {
            if (__result != null && MercMode.State.IsActive && ContractRun.Active)
                PreplacedEnemies.RecordSpawn(__result);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to record a spawned enemy group", e);
        }
    }
}
