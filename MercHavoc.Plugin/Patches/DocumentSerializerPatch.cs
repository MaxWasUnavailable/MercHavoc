using System;
using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Puts the game's document persistence (unlocks, resources, loadouts, favourites) in the loaded outfit's slot root
///     and refuses it without one, so the game never reads, writes or deletes the vanilla save.
/// </summary>
[HarmonyPatch(typeof(DocumentSerializer), nameof(DocumentSerializer.GetPath))]
[Feature(OutfitSession.FeatureName)]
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
    // Fails closed: without a loaded outfit there is no save root, and the caller gets an exception instead of the
    // vanilla one. Everything that can fail in starting a session (slot validation, path building) runs in
    // OutfitSession.TryStart, which starts no session on failure; here the root is only read.
    [HarmonyPrefix]
    private static bool GetPathPrefix(ref string __result)
    {
        try
        {
            __result = OutfitSession.RequireSaveRoot();
            return false;
        }
        catch (InvalidOperationException e)
        {
            MercHavocPlugin.Log.Error($"Refused the game's save folder: {e.Message}");
            throw;
        }
    }
}
