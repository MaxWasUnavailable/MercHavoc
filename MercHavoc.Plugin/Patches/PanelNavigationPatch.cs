using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Units;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Escape and Back close an open vehicle builder by deactivating it, which skips <c>VehicleBuilderPanel.ClosePanel</c>;
///     this runs the builder's close handling (<see cref="BuilderPanel.OnClosed" />) when they did.
/// </summary>
[HarmonyPatch(typeof(PanelNavigation), nameof(PanelNavigation.ClosePanel))]
[Feature(UnitBay.FeatureName)]
internal static class PanelNavigationPatch
{
    [HarmonyPrefix]
    private static void ClosePanelPrefix(out bool __state)
    {
        __state = false;
        try
        {
            __state = MercMode.State.IsActive && BuilderPanel.IsOpen();
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to check the vehicle builder before Escape or Back closes a panel", e);
        }
    }

    [HarmonyPostfix]
    private static void ClosePanelPostfix(bool __state)
    {
        try
        {
            if (__state && !BuilderPanel.IsOpen())
                BuilderPanel.OnClosed();
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to close the vehicle builder after Escape or Back", e);
        }
    }
}
