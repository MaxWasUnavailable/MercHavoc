using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Hides the escape menu's "Report a Problem" and "Feedback Form" buttons, which send reports to the game's developer:
///     a game running MercHavoc is a modded game, so its reports don't belong there. Applies wherever the mod is loaded,
///     not only in merc mode.
/// </summary>
[HarmonyPatch(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager.Start))]
[Feature("Hide report buttons")]
[RequiresMember(typeof(UiEscapeMenuManager), nameof(UiEscapeMenuManager._pauseWindow))]
internal static class UiEscapeMenuManagerReportPatch
{
    private static readonly string[] ReportButtons = ["BugReportButton", "FeedbackButton"];

    [HarmonyPostfix]
    private static void StartPostfix(UiEscapeMenuManager __instance)
    {
        try
        {
            if (__instance._pauseWindow == null)
                return;
            foreach (var button in __instance._pauseWindow.GetComponentsInChildren<SteamLinkOpener>(true))
                if (Array.IndexOf(ReportButtons, button.name) >= 0)
                    button.gameObject.SetActive(false);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not hide the escape menu's report buttons", e);
        }
    }
}
