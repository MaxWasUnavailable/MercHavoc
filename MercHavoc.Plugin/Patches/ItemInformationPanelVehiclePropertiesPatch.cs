using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Hides the reward multiplier from a chassis' item stats (the Unit Bay's and the market's chassis details) in merc mode.</summary>
[HarmonyPatch(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties.BuildVehicleList))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._specialRewardMultiplierProperty))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._specialSubheader))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._specialIntegratedAPSProperty))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._specialIntegratedTurretProperty))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._specialDozerBladesProperty))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._specialAblativeArmorProperty))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._specialRearmSpeedProperty))]
[RequiresMember(typeof(ItemInformationPanel_VehicleProperties), nameof(ItemInformationPanel_VehicleProperties._radarRangeProperty))]
internal static class ItemInformationPanelVehiclePropertiesPatch
{
    [HarmonyPostfix]
    private static void BuildVehicleListPostfix(ItemInformationPanel_VehicleProperties __instance) =>
        RewardMultiplierStat.Hide(__instance._specialRewardMultiplierProperty, __instance._specialSubheader,
            __instance._specialIntegratedAPSProperty, __instance._specialIntegratedTurretProperty, __instance._specialDozerBladesProperty,
            __instance._specialAblativeArmorProperty, __instance._specialRearmSpeedProperty, __instance._radarRangeProperty);
}
