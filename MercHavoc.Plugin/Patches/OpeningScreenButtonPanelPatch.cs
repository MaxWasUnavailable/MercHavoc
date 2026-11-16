using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI;

namespace MercHavoc.Plugin.Patches;

/// <summary>Sets up the title screen's buttons for MercHavoc in place of the game's (<see cref="TitleMenu" />).</summary>
[HarmonyPatch(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel.Start))]
[Feature(TitleMenu.FeatureName)]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._confirmationPanel))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel._optionsPanel))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel.SetupOptionsButton))]
[RequiresMember(typeof(OpeningScreenButtonPanel), nameof(OpeningScreenButtonPanel.SetupExitButton))]
internal static class OpeningScreenButtonPanelPatch
{
    // Skipping prefix: the game's Start checks the vanilla save folder and wires Continue to load the vanilla save and
    // New Game to delete it (DocumentSerializer.DeleteSaveData) before loading the game's new-game scenes. MercHavoc
    // gives Continue and New Game its own actions; the panels, Options and Exit are set up as the game does.
    // Fails closed (logs and rethrows): the game's Start never runs, so a failure leaves no button with a vanilla save
    // action.
    [HarmonyPrefix]
    private static bool StartPrefix(OpeningScreenButtonPanel __instance)
    {
        try
        {
            if (__instance._confirmationPanel != null)
                __instance._confirmationPanel.SetActive(false);
            if (__instance._optionsPanel != null)
                __instance._optionsPanel.SetActive(false);
            __instance.SetupOptionsButton();
            __instance.SetupExitButton();
            TitleMenu.Install(__instance);
            return false;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not set up the title screen's buttons", e);
            throw;
        }
    }
}
