using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Refits the outfit's selected unit with what was fitted when the vehicle builder closes, and shows the launch
///     buttons that opening it from the Unit Bay hid.
/// </summary>
[HarmonyPatch(typeof(VehicleBuilderPanel), nameof(VehicleBuilderPanel.ClosePanel))]
[Feature(UnitBay.FeatureName)]
internal static class VehicleBuilderPanelPatch
{
    [HarmonyPostfix]
    private static void ClosePanelPostfix()
    {
        BuilderPanel.OnClosed();
    }
}
