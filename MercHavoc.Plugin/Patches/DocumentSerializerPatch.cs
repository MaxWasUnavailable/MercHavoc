using System;
using System.Linq;
using HarmonyLib;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Redirects the game's document persistence (unlocks, resources, loadouts, favourites) to the active merc-mode
///     slot root, so a merc-mode session never touches the vanilla save.
/// </summary>
[HarmonyPatch(typeof(DocumentSerializer), nameof(DocumentSerializer.GetPath))]
internal static class DocumentSerializerPatch
{
    /// <summary>True if <paramref name="harmony" /> has applied this patch.</summary>
    internal static bool IsApplied(Harmony harmony)
    {
        var info = Harmony.GetPatchInfo(AccessTools.Method(typeof(DocumentSerializer), nameof(DocumentSerializer.GetPath)));
        return info != null && info.Prefixes.Any(prefix => prefix.owner == harmony.Id);
    }

    // Skipping prefix: replaces the vanilla Saves/Save1 root with the slot root. Skipping the original also skips
    // ImportDemoSave, which would move a demo save into Save1.
    [HarmonyPrefix]
    private static bool GetPathPrefix(ref string __result)
    {
        try
        {
            var saveRoot = MercMode.State.SaveRoot;
            if (saveRoot == null)
                return true;

            __result = saveRoot;
            return false;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Save root redirect failed; using the vanilla save root", e);
            return true;
        }
    }
}
