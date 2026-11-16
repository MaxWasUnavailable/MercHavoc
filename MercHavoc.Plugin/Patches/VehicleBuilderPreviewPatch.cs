using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Shows the selected unit's title beside the chassis name in the vehicle builder, after the game sets the name each frame.</summary>
[HarmonyPatch(typeof(VehicleBuilderPreview), nameof(VehicleBuilderPreview.UpdateVehiclePreview))]
[Feature(UnitBay.FeatureName)]
internal static class VehicleBuilderPreviewPatch
{
    private static bool _failed;

    [HarmonyPostfix]
    private static void Postfix(VehicleBuilderPreview __instance)
    {
        if (!MercMode.State.IsActive || _failed)
            return;

        try
        {
            BuilderTitle.Show(__instance);
        }
        catch (Exception e)
        {
            // Runs every frame: one failure is logged and turns the title off for the session.
            _failed = true;
            MercHavocPlugin.Log.Error("Failed to show the selected unit in the vehicle builder; it isn't shown for this session", e);
        }
    }
}
