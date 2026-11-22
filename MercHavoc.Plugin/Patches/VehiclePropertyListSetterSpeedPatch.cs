using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Shows the active unit's speed traits in the vehicle builder's top speed stat (<see cref="BuilderSpeed" />).</summary>
[HarmonyPatch(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter.SetMovementProperties))]
[Feature(BuilderSpeed.FeatureName)]
internal static class VehiclePropertyListSetterSpeedPatch
{
    [HarmonyPostfix]
    private static void Postfix(VehiclePropertyListSetter __instance, VehicleItemData itemData)
    {
        try
        {
            BuilderSpeed.Show(__instance, itemData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to show the active unit's speed traits in the vehicle builder; it shows the chassis's speed", e);
        }
    }
}
