using System;
using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Squads;
using MercHavoc.Plugin.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Samples.RebindUI;
using UnityEngine.InputSystem.Utilities;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Keeps the squad rows of the key rebinding page (<see cref="SquadKeyRows" />) apart from the game's saved bindings,
///     and makes a rebind that takes a key of the other side, a squad key for a game action or the reverse, ask the
///     game's duplicate question as a rebind within one side does.
/// </summary>
[HarmonyPatch(typeof(RebindActionUI))]
[Feature(SquadKeyRows.FeatureName)]
[RequiresMember(typeof(RebindActionUI), nameof(RebindActionUI.m_Action))]
internal static class RebindActionUIPatch
{
    /// <summary>True if <paramref name="harmony" /> holds this class's save and load prefixes.</summary>
    internal static bool IsApplied(Harmony harmony) =>
        new[] { nameof(RebindActionUI.SaveActionBinding), nameof(RebindActionUI.LoadActionBinding) }
            .All(method => Harmony.GetPatchInfo(AccessTools.Method(typeof(RebindActionUI), method)) is { } info &&
                           info.Prefixes.Any(prefix => prefix.owner == harmony.Id && prefix.PatchMethod.DeclaringType == typeof(RebindActionUIPatch)));

    // Skipping prefix: the game saves a row's whole action map under one PlayerPrefs key, so a squad row would replace the
    // game's saved bindings with the squad map's. A squad row saves the squad keys' own file instead.
    [HarmonyPatch(nameof(RebindActionUI.SaveActionBinding))]
    [HarmonyPrefix]
    private static bool SaveActionBindingPrefix(RebindActionUI __instance)
    {
        if (!IsSquadRow(__instance))
            return true;
        SquadKeys.Save();
        return false;
    }

    // Skipping prefix: loading the game's saved bindings into the squad map would drop the squad keys' overrides.
    [HarmonyPatch(nameof(RebindActionUI.LoadActionBinding))]
    [HarmonyPrefix]
    private static bool LoadActionBindingPrefix(RebindActionUI __instance) => !IsSquadRow(__instance);

    // The game looks for a duplicate in the rebound action's own map only.
    [HarmonyPatch(nameof(RebindActionUI.IsBindingDuplicate))]
    [HarmonyPostfix]
    private static void IsBindingDuplicatePostfix(InputAction action, int bindingIndex, ref InputAction otherAction, ref int otherBindingIndex,
        ref bool __result)
    {
        if (__result)
            return;
        try
        {
            var path = action.bindings[bindingIndex].effectivePath;
            if (string.IsNullOrEmpty(path))
                return;
            var others = SquadKeys.Owns(action) ? SquadKeyRows.GameActions : SquadKeys.Rows.Select(r => r.Action);
            foreach (var other in others)
            {
                var index = other.bindings.IndexOf(b => string.Equals(b.effectivePath, path, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                    continue;
                otherAction = other;
                otherBindingIndex = index;
                __result = true;
                return;
            }
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Could not check the rebound key against the other side's keys", e);
        }
    }

    private static bool IsSquadRow(RebindActionUI row) => row.m_Action != null && SquadKeys.Owns(row.m_Action.action);
}
