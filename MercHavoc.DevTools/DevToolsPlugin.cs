using System.IO;
using BepInEx;
using MercHavoc.Common;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;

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

        var enabled = Config.Bind("CommandChannel", "Enabled", ChannelEnabledByDefault,
            "Run debug commands appended to BepInEx/config/MercHavoc/commands.txt; results go to responses.txt next to it and to the log.").Value;
        if (!enabled)
        {
            logger.Info("Command channel disabled");
            return;
        }

        CommandRegistry.RegisterAll(typeof(DevToolsPlugin).Assembly, logger);
        Directory.CreateDirectory(DevToolsPaths.Root);
        CommandChannel.Create(logger);
        logger.Info($"Command channel listening on {DevToolsPaths.CommandFile}");
    }
}
