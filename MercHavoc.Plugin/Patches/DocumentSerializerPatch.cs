using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Redirects the game's document persistence (unlocks, resources, loadouts, favourites) to the active merc-mode
///     slot root, so a merc-mode session never touches the vanilla save.
/// </summary>
[HarmonyPatch(typeof(DocumentSerializer), nameof(DocumentSerializer.GetPath))]
[Feature(MercMode.FeatureName)]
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
    // Fails closed instead of falling back to vanilla: in merc mode a vanilla fallback would write merc data into
    // the vanilla save. Everything that can fail (slot validation, path building) runs in MercMode.TryEnter, which
    // leaves merc mode off on failure; here the root is only read.
    [HarmonyPrefix]
    private static bool GetPathPrefix(ref string __result)
    {
        var saveRoot = MercMode.State.SaveRoot;
        if (saveRoot == null)
            return true;

        __result = saveRoot;
        return false;
    }
}
