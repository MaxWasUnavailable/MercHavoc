using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Refits the outfit's selected unit with what was fitted when the vehicle builder closes, and shows the launch
///     buttons that opening it from the hub hid.
/// </summary>
[HarmonyPatch(typeof(VehicleBuilderPanel), nameof(VehicleBuilderPanel.ClosePanel))]
[Feature(UnitBay.FeatureName)]
internal static class VehicleBuilderPanelPatch
{
    [HarmonyPostfix]
    private static void ClosePanelPostfix()
    {
        BuilderPanel.ShowLaunchButtons();
        if (MercMode.State.IsActive && ActiveOutfit.Company != null)
            UnitBay.CommitSafely();
    }
}
