using HarmonyLib;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;

namespace MercHavoc.DevTools.Patches;

/// <summary>
///     Skips <see cref="SteamStatIterator" /> increments while suppression is enabled, so development sessions
///     leave the player's Steam usage stats alone. The counter is exposed to <c>dump-state</c> as
///     <c>steam-stats-suppressed</c>.
/// </summary>
[HarmonyPatch]
public static class SteamStatIteratorPatch
{
    private static ILogger? _logger;
    private static bool _enabled;
    private static int _suppressed;

    public static void Configure(bool enabled, ILogger logger)
    {
        _enabled = enabled;
        _logger = logger;
        DebugState.Register("steam-stats-suppressed", () => _enabled ? _suppressed : "off");
    }

    // Skipping prefixes: the game's Steam stats manager turns these events into Steam stat writes,
    // and there is no narrower point that keeps the writes from happening.
    [HarmonyPatch(typeof(SteamStatIterator), nameof(SteamStatIterator.IncrementStat))]
    [HarmonyPrefix]
    private static bool SkipIncrementStat() => Suppress();

    [HarmonyPatch(typeof(SteamStatIterator), nameof(SteamStatIterator.IncrementStats))]
    [HarmonyPrefix]
    private static bool SkipIncrementStats() => Suppress();

    /// <summary>Returns false (skip the original) while suppression is on.</summary>
    private static bool Suppress()
    {
        if (!_enabled) return true;
        if (_suppressed++ == 0) _logger?.Info("Steam stat increments suppressed by DevTools");
        return false;
    }
}
