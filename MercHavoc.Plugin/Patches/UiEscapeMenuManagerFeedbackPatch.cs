using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI.Native;
using MercHavoc.Plugin.UI.Native.Feedback;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Adds a Feedback button, a copy of Continue, to the escape menu over its Exit; it opens the feedback form
///     (<see cref="FeedbackScreen" />) over the menu, which keeps the game paused.
/// </summary>
[HarmonyPatch(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager.Start))]
[Feature(FeedbackScreen.FeatureName)]
[RequiresMember(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager._continueButton))]
[RequiresMember(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager._exitButton))]
internal static class UiEscapeMenuManagerFeedbackPatch
{
    [HarmonyPostfix]
    private static void StartPostfix(UiEscapeMenuManager __instance)
    {
        try
        {
            if (!FeedbackScreen.IsAvailable || __instance._continueButton == null || __instance._exitButton == null)
                return;

            var copy = NativeClone.Instantiate(__instance._continueButton.gameObject, __instance._continueButton.transform.parent, "MercHavoc.FeedbackButton");
            copy.transform.SetSiblingIndex(__instance._exitButton.transform.GetSiblingIndex());
            copy.GetComponentInChildren<TMP_Text>(true).text = "Feedback";
            copy.GetComponent<Button>().onClick.AddListener(() => Show(__instance));
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not add the escape menu's Feedback button", e);
        }
    }

    private static void Show(UiEscapeMenuManager menu)
    {
        try
        {
            FeedbackScreen.Show(menu._continueButton.GetComponentInParent<Canvas>().rootCanvas);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not open the feedback form", e);
        }
    }
}
