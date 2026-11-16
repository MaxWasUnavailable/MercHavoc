using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Hides the reward multiplier from the vehicle builder's stats in merc mode.</summary>
[HarmonyPatch(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter.SetProperties))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialRewardMultiplierProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialSubheader))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialIntegratedAPSProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialIntegratedTurretProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialDozerBladesProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialAblativeArmorProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialRearmSpeedProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialReloadSpeedProperty))]
[RequiresMember(typeof(VehiclePropertyListSetter), nameof(VehiclePropertyListSetter._specialRadarRangeProperty))]
internal static class VehiclePropertyListSetterPatch
{
    [HarmonyPostfix]
    private static void SetPropertiesPostfix(VehiclePropertyListSetter __instance) =>
        RewardMultiplierStat.Hide(__instance._specialRewardMultiplierProperty, __instance._specialSubheader,
            __instance._specialIntegratedAPSProperty, __instance._specialIntegratedTurretProperty, __instance._specialDozerBladesProperty,
            __instance._specialAblativeArmorProperty, __instance._specialRearmSpeedProperty, __instance._specialReloadSpeedProperty,
            __instance._specialRadarRangeProperty);
}
