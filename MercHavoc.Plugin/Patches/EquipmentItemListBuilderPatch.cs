using System.Collections.Generic;
using HarmonyLib;
using ManagerData;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Lists only the weapons and modules the active unit can still be fitted with, each card labelled
///     with how many are left to fit and item variants after their base items, without the category headers left with
///     no cards.
/// </summary>
[HarmonyPatch(typeof(EquipmentItemListBuilder))]
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(EquipmentItemListBuilder), nameof(EquipmentItemListBuilder._itemsData))]
internal static class EquipmentItemListBuilderPatch
{
    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadEquipmentLists))]
    [HarmonyPrefix]
    private static void LoadEquipmentListsPrefix(EquipmentItemListBuilder __instance, out ListBuild __state) => __state = Begin(__instance);

    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadEquipmentLists))]
    [HarmonyFinalizer]
    private static void LoadEquipmentListsFinalizer(EquipmentItemListBuilder __instance, ListBuild __state) => End(__instance, __state);

    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadModuleLists))]
    [HarmonyPrefix]
    private static void LoadModuleListsPrefix(EquipmentItemListBuilder __instance, out ListBuild __state) => __state = Begin(__instance);

    [HarmonyPatch(nameof(EquipmentItemListBuilder.LoadModuleLists))]
    [HarmonyFinalizer]
    private static void LoadModuleListsFinalizer(EquipmentItemListBuilder __instance, ListBuild __state) => End(__instance, __state);

    private static ListBuild Begin(EquipmentItemListBuilder list) => new(BuilderItems.Narrow(list._itemsData), BuilderCards.RowCount(list));

    private static void End(EquipmentItemListBuilder list, ListBuild build)
    {
        BuilderItems.Restore(list._itemsData, build.All);
        BuilderCards.Label(list);
        if (build.All != null)
            BuilderCards.GroupVariants(list, build.PreviousRows);
        BuilderCards.HideEmptyHeaders(list);
    }

    // The items the list is narrowed from, or null when it isn't, and how many rows it held before.
    private readonly struct ListBuild(List<ItemData>? all, int previousRows)
    {
        public List<ItemData>? All { get; } = all;
        public int PreviousRows { get; } = previousRows;
    }
}
