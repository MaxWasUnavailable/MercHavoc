using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Keeps merc-mode play out of the player's Steam stats: skips the game's per-stat Steam write while merc mode is
///     active. The game sets no achievements itself, so achievements derived from these stats are covered too. The
///     number of skipped writes is exposed to <c>dump-state</c> as <c>merc-steam-stats-suppressed</c>.
/// </summary>
[HarmonyPatch(typeof(SteamStatsManager), nameof(SteamStatsManager.IncrementSteamStat))]
[Feature(FeatureName)]
internal static class SteamStatsManagerPatch
{
    /// <summary>The self-check feature of the merc-mode Steam stats guard.</summary>
    internal const string FeatureName = "Steam stats guard";

    private static ILogger? _logger;
    private static int _suppressed;

    internal static void Initialize(ILogger logger, Harmony harmony)
    {
        _logger = logger;
        var applied = IsApplied(harmony);
        DebugState.Register("merc-steam-stats-suppressed", () => applied ? _suppressed : "unavailable");
        if (!applied)
            logger.Error("Steam stats guard is not applied; merc-mode play counts toward the player's Steam stats");
    }

    private static bool IsApplied(Harmony harmony)
    {
        var info = Harmony.GetPatchInfo(AccessTools.Method(typeof(SteamStatsManager), nameof(SteamStatsManager.IncrementSteamStat)));
        return info != null && info.Prefixes.Any(prefix => prefix.owner == harmony.Id);
    }

    // Skipping prefix: this is the only place the game turns a stat increment into a Steam stat write, so
    // skipping it in merc mode drops exactly those writes and nothing else.
    [HarmonyPrefix]
    private static bool IncrementSteamStatPrefix(string APIName)
    {
        if (!MercMode.State.IsActive)
            return true;

        if (_suppressed++ == 0)
            _logger?.Info($"Steam stat write '{APIName}' skipped in merc mode; further skips are counted in dump-state");
        return false;
    }
}
