using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Starts the player's unit at its condition once the game has sized its pooled health (see <see cref="UnitHull" />).</summary>
/// <remarks>
///     A patch because no event follows <c>SetupHealthHandler</c>, which <c>PlayerHealthHandler.Start</c> runs after the
///     vehicle has spawned and which sets the pool to full.
/// </remarks>
[HarmonyPatch(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler.SetupHealthHandler))]
[Feature(UnitHull.FeatureName)]
[RequiresMember(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler._healthHandler))]
[RequiresMember(typeof(PlayerHealthHandler), nameof(PlayerHealthHandler._playerLoadoutData))]
internal static class PlayerHealthHandlerPatch
{
    [HarmonyPostfix]
    private static void SetupHealthHandlerPostfix(PlayerHealthHandler __instance)
    {
        if (!MercMode.State.IsActive)
            return;

        try
        {
            UnitHull.OnPlayerHealthSetUp(__instance._healthHandler, __instance._playerLoadoutData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to apply the unit's condition to the player's vehicle; it deploys at full health", e);
        }
    }
}
