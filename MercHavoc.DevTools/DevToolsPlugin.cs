using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using MercHavoc.Common;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Patching;
using MercHavoc.DevTools.Patches;

namespace MercHavoc.DevTools;

/// <summary>
///     BepInEx entry point for MercHavoc.DevTools. Registers the built-in debug commands and starts the command
///     channel when it is enabled in the config.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class DevToolsPlugin : BaseUnityPlugin
{
#if DEBUG
    private const bool ChannelEnabledByDefault = true;
#else
    private const bool ChannelEnabledByDefault = false;
#endif

    private void Awake()
    {
        ILogger logger = new BepInExLoggerAdapter(Logger);

        var suppressStats = Config.Bind("Steam", "SuppressStats", true,
            Advanced("Skip the game's Steam stat increments so development sessions don't alter the player's stats.")).Value;
        SteamStatIteratorPatch.Configure(suppressStats, logger);
        SteamInitPatch.Configure(Config.Bind("Steam", "Offline", false,
            Advanced("Keep the game from connecting to Steam, so the session doesn't show as playing and doesn't hold up Steam's updates. Steam features such as workshop vehicle mods are unavailable.")).Value, logger);
        UnityEngine.Application.runInBackground = Config.Bind("Session", "RunInBackground", true,
            Advanced("Keep the game running while its window is unfocused, so scene loads and the command channel don't stall.")).Value;
        if (Config.Bind("Session", "Muted", false, Advanced("Play no sound.")).Value)
            UnityEngine.AudioListener.volume = 0f;
        var failures = Patcher.ApplyPatches(typeof(DevToolsPlugin).Assembly, new Harmony(MyPluginInfo.PLUGIN_GUID), logger);
        if (failures > 0) logger.Error($"{failures} DevTools patch(es) failed to apply");

        var enabled = Config.Bind("CommandChannel", "Enabled", ChannelEnabledByDefault,
            Advanced("Run debug commands appended to BepInEx/config/MercHavoc/commands.txt; results go to responses.txt next to it and to the log.")).Value;
        if (!enabled)
        {
            logger.Info("Command channel disabled");
            return;
        }

        CommandRegistry.RegisterAll(typeof(DevToolsPlugin).Assembly, logger);
        SyntheticClicks.Enabled = true;
        Directory.CreateDirectory(DevToolsPaths.Root);
        CommandChannel.Create(logger);
        logger.Info($"Command channel listening on {DevToolsPaths.CommandFile}");
    }

    // A development setting, which the mod menu shows among the advanced ones only.
    private static ConfigDescription Advanced(string description) => new(description, null, "Advanced");
}
