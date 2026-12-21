using HarmonyLib;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using Steamworks;

namespace MercHavoc.DevTools.Patches;

/// <summary>
///     Keeps <see cref="SteamAPI.Init" /> from connecting to the running Steam client while offline mode is on,
///     so a development session doesn't show as the game being played and doesn't hold up Steam's updates. The game
///     then runs with <c>SteamManager.Initialized</c> false, as it does when Steam is missing. Exposed to
///     <c>dump-state</c> as <c>steam-offline</c>.
/// </summary>
[HarmonyPatch]
public static class SteamInitPatch
{
    private static ILogger? _logger;
    private static bool _enabled;

    public static void Configure(bool enabled, ILogger logger)
    {
        _enabled = enabled;
        _logger = logger;
        DebugState.Register("steam-offline", () => _enabled);
    }

    // Skipping prefix: Init is the call that attaches the process to the Steam client, and nothing narrower
    // keeps it from connecting.
    [HarmonyPatch(typeof(SteamAPI), nameof(SteamAPI.Init))]
    [HarmonyPrefix]
    private static bool SkipInit(ref bool __result)
    {
        if (!_enabled) return true;
        __result = false;
        _logger?.Info("Steam init skipped by DevTools (offline)");
        return false;
    }
}
