using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Debriefs;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;
using Units.ComponentSystem;

namespace MercHavoc.Plugin.Patches;

/// <summary>Counts the enemies destroyed in a contract's mission for its salvage (see <see cref="ContractRun.RecordKill" />).</summary>
/// <remarks>
///     A patch rather than <c>CoreComponent.OnCoreDestroyed</c>: that event passes only the localized name, with no
///     instance for the side check or the stable <c>_coreName</c>.
/// </remarks>
[HarmonyPatch(typeof(CoreComponent), nameof(CoreComponent.CoreDeath))]
[Feature(ContractRun.SalvageFeatureName)]
[RequiresMember(typeof(CoreComponent), nameof(CoreComponent._coreName))]
internal static class CoreComponentPatch
{
    // The layer of the player's side: the player's own drones and other units fighting for it.
    private const int PlayerSideLayer = 6;

    [HarmonyPostfix]
    private static void CoreDeathPostfix(CoreComponent __instance)
    {
        if (!MercMode.State.IsActive || !ContractRun.Active)
            return;

        try
        {
            if (__instance.gameObject.layer != PlayerSideLayer)
                ContractRun.RecordKill(new CoreKill(__instance._coreName));
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to count a destroyed enemy for salvage", e);
        }
    }
}
