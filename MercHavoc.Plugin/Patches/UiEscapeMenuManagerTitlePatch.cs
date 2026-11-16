using System;
using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Shows the escape menu's Exit button in the main game menu, where the game keeps it hidden, as "Exit to Title":
///     it closes the menu and returns to the title screen, which ends the outfit's session
///     (<see cref="SessionFlow.ReturnToTitle" />). The mission scenes' Exit stays the game's.
/// </summary>
[HarmonyPatch(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager.Start))]
[Feature(FeatureName)]
[RequiresMember(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager._exitButton))]
[RequiresMember(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager.ToggleWindow))]
internal static class UiEscapeMenuManagerTitlePatch
{
    /// <summary>The self-check feature of the main game menu's way back to the title screen.</summary>
    public const string FeatureName = "Exit to title";

    private const string Label = "Exit to Title";

    [HarmonyPostfix]
    private static void StartPostfix(UiEscapeMenuManager __instance)
    {
        try
        {
            if (!MercMode.State.IsActive || __instance.gameObject.scene.name != SessionFlow.HubScene)
                return;
            if (__instance._exitButton == null)
            {
                MercHavocPlugin.Log.Warn("The main game menu's escape menu has no Exit button; it offers no way back to the title screen");
                return;
            }

            var button = __instance._exitButton;
            // The game's localisation would set the label back to its own; the button's own listeners leave the mission.
            foreach (var component in button.GetComponentsInChildren<Behaviour>(true)
                         .Where(c => c.GetType().Namespace?.StartsWith("UnityEngine.Localization") == true))
                component.enabled = false;
            var text = button.GetComponentInChildren<TMP_Text>(true);
            if (text != null)
                text.text = Label;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => ExitToTitle(__instance));
            button.gameObject.SetActive(true);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not set up the escape menu's Exit to Title", e);
        }
    }

    private static void ExitToTitle(UiEscapeMenuManager menu)
    {
        try
        {
            // The open menu has paused the game; the time scale outlives the scene.
            menu.ToggleWindow();
            Time.timeScale = 1f;
            SessionFlow.ReturnToTitle();
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not return to the title screen", e);
        }
    }
}
