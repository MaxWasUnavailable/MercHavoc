using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>Refits the outfit's selected unit with what was fitted when the vehicle builder closes.</summary>
[HarmonyPatch(typeof(VehicleBuilderPanel), nameof(VehicleBuilderPanel.ClosePanel))]
[Feature(UnitBay.FeatureName)]
internal static class VehicleBuilderPanelPatch
{
    [HarmonyPostfix]
    private static void ClosePanelPostfix()
    {
        if (MercMode.State.IsActive && ActiveOutfit.Company != null)
            UnitBay.CommitSafely();
    }
}
