using System.Collections.Generic;
using HarmonyLib;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Lists only the outfit's chassis in the vehicle builder.</summary>
[HarmonyPatch(typeof(VehicleItemListBuilder), nameof(VehicleItemListBuilder.BuildList))]
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(VehicleItemListBuilder), nameof(VehicleItemListBuilder._itemsData))]
internal static class VehicleItemListBuilderPatch
{
    [HarmonyPrefix]
    private static void BuildListPrefix(VehicleItemListBuilder __instance, out List<ItemData>? __state) =>
        __state = BuilderItems.Narrow(__instance._itemsData);

    [HarmonyFinalizer]
    private static void BuildListFinalizer(VehicleItemListBuilder __instance, List<ItemData>? __state) =>
        BuilderItems.Restore(__instance._itemsData, __state);
}
