using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Contracts;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Sets the mission's spawns through <see cref="SquadStart" /> while the running contract defends sites, so the squad
///     drops beside them.
/// </summary>
[HarmonyPatch(typeof(MissionPlayerSpawner), nameof(MissionPlayerSpawner.SetSpawns))]
[Feature(SquadStart.FeatureName)]
internal static class MissionPlayerSpawnerPatch
{
    // Skipping prefix: the game spawns the player's unit before it places the extraction, and the defended sites can be
    // placed by the extraction, so SquadStart places the extraction and the sites first and spawns the unit beside them.
    [HarmonyPrefix]
    private static bool SetSpawnsPrefix(MissionPlayerSpawner __instance)
    {
        try
        {
            return !SquadStart.Applies || !SquadStart.SetSpawns(__instance);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to set the mission's spawns beside the defended sites; the game sets them", e);
            return true;
        }
    }
}
