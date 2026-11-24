using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Comms;
using UI.Dialogue;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Silences the game's own dialogue, in every scene, and passes the names of the silenced lines to
///     <see cref="MissionComms.NoteSilenced" />, which takes an escorted vehicle's reports as events. The asset names of the silenced lines are exposed to
///     <c>dump-state</c> as <c>silenced-dialogue</c>.
/// </summary>
[HarmonyPatch(typeof(DialogueHandler), nameof(DialogueHandler.Play))]
[Feature(FeatureName)]
[RequiresMember(typeof(DialogueHandler), nameof(DialogueHandler._data))]
internal static class DialogueHandlerPatch
{
    /// <summary>The self-check feature of the dialogue patches.</summary>
    internal const string FeatureName = "Silent dialogue";

    private static readonly Dictionary<string, int> Silenced = new();

    internal static void Initialize(Harmony harmony)
    {
        var applied = IsApplied(harmony);
        DebugState.Register("silenced-dialogue", () => applied ? Describe() : "unavailable");
    }

    private static bool IsApplied(Harmony harmony)
    {
        var info = Harmony.GetPatchInfo(AccessTools.Method(typeof(DialogueHandler), nameof(DialogueHandler.Play)));
        return info != null && info.Prefixes.Any(prefix => prefix.owner == harmony.Id);
    }

    private static string Describe() => Silenced.Count == 0
        ? "none"
        : string.Join(", ", Silenced.OrderBy(line => line.Key, StringComparer.Ordinal).Select(line => $"{line.Key} x{line.Value}"));

    // Skipping prefix: the lines belong to the vanilla campaign, and raising OnDialogueEvent is all Play does. Unity
    // calls it by name a delay after the UnityEvent that asked for the line, so the rest of that event still runs.
    [HarmonyPrefix]
    private static bool PlayPrefix(DialogueHandler __instance)
    {
        var line = __instance._data == null ? "(none)" : __instance._data.name;
        Silenced[line] = Silenced.TryGetValue(line, out var count) ? count + 1 : 1;
        MissionComms.NoteSilenced(line);
        return false;
    }
}
