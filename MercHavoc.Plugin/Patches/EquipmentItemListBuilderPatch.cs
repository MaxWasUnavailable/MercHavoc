using System.Collections.Generic;
using HarmonyLib;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Lists only the weapons, support items and modules the selected unit can still be fitted with, each card labelled
///     with how many are left to fit, without the category headers left with no cards.
/// </summary>
[HarmonyPatch(typeof(EquipmentItemListBuilder))]
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(EquipmentItemListBuilder), nameof(EquipmentItemListBuilder._itemsData))]
internal static class EquipmentItemListBuilderPatch
{
    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadEquipmentLists))]
    [HarmonyPrefix]
    private static void LoadEquipmentListsPrefix(EquipmentItemListBuilder __instance, out List<ItemData>? __state) =>
        __state = BuilderItems.Narrow(__instance._itemsData);

    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadEquipmentLists))]
    [HarmonyFinalizer]
    private static void LoadEquipmentListsFinalizer(EquipmentItemListBuilder __instance, List<ItemData>? __state)
    {
        BuilderItems.Restore(__instance._itemsData, __state);
        BuilderCards.Label(__instance);
        BuilderCards.HideEmptyHeaders(__instance);
    }

    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadModuleLists))]
    [HarmonyPrefix]
    private static void LoadModuleListsPrefix(EquipmentItemListBuilder __instance, out List<ItemData>? __state) =>
        __state = BuilderItems.Narrow(__instance._itemsData);

    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadModuleLists))]
    [HarmonyFinalizer]
    private static void LoadModuleListsFinalizer(EquipmentItemListBuilder __instance, List<ItemData>? __state)
    {
        BuilderItems.Restore(__instance._itemsData, __state);
        BuilderCards.Label(__instance);
        BuilderCards.HideEmptyHeaders(__instance);
    }
}
