using HarmonyLib;
using MercHavoc.Common.Requirements;
using UI.Dialogue;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Ignores the skip dialogue key while the comms box plays nothing. The game doesn't check that, and would type the
///     box's preset dialogue, the tutorial's introduction, into the hidden box.
/// </summary>
[HarmonyPatch(typeof(DialogueBoxHandler), nameof(DialogueBoxHandler.SkipDialogue))]
[Feature(DialogueHandlerPatch.FeatureName)]
[RequiresMember(typeof(DialogueBoxHandler), nameof(DialogueBoxHandler.IsPlaying))]
internal static class DialogueBoxHandlerPatch
{
    // Skipping prefix: without a line there is nothing to skip.
    [HarmonyPrefix]
    private static bool SkipDialoguePrefix(DialogueBoxHandler __instance) => __instance.IsPlaying;
}
