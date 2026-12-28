using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Keeps clicks on the squad order panel and the order wheel from firing the player's weapons (see
///     <see cref="SquadPanel.HoldsPointer" /> and <see cref="OrderWheel.HoldsFire" />).
/// </summary>
[HarmonyPatch(typeof(PlayerInputController), nameof(PlayerInputController.CheckShootingGroups))]
[Feature(SquadPanel.FeatureName)]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController._playerInput))]
internal static class PlayerInputControllerPatch
{
    private const string MouseScheme = "Keyboard&Mouse";

    // Skips the shoot input for the frame: the game reads its fire buttons without checking the pointer, so a press on
    // the panel or the wheel would also fire the first weapon group.
    [HarmonyPrefix]
    private static bool CheckShootingGroupsPrefix(PlayerInputController __instance)
    {
        try
        {
            return __instance._playerInput == null ||
                   __instance._playerInput.currentControlScheme != MouseScheme || !SquadPanel.HoldsPointer() && !OrderWheel.HoldsFire();
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not check the pointer against the squad panel and the order wheel", e);
            return true;
        }
    }
}
