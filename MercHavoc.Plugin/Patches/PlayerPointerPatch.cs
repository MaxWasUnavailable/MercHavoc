using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Patches;

/// <summary>Keeps the player's aim, and the camera that leans toward it, where it is while the order wheel is open.</summary>
[HarmonyPatch(typeof(PlayerInputController), nameof(PlayerInputController.CheckMousePosition))]
[Feature(OrderWheel.FeatureName)]
internal static class PlayerPointerPatch
{
    // Skips reading the pointer: it picks on the wheel, and following it would swing the weapons and move the ground under
    // the wheel.
    [HarmonyPrefix]
    private static bool CheckMousePositionPrefix() => !OrderWheel.IsOpen;
}
