using BepInEx;
using HarmonyLib;
using MercHavoc.Common;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Patching;

namespace MercHavoc.Plugin;

/// <summary>
///     BepInEx entry point for MercHavoc. Applies the Harmony patches once; patches stay applied for the
///     lifetime of the process, independent of this component's GameObject.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class MercHavocPlugin : BaseUnityPlugin
{
    internal static Harmony Harmony { get; } = new(MyPluginInfo.PLUGIN_GUID);

    private void Awake()
    {
        ILogger logger = new BepInExLoggerAdapter(Logger);
        logger.Info($"Loading {MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION}");

        var failures = Patcher.ApplyPatches(typeof(MercHavocPlugin).Assembly, Harmony, logger);
        CommandRegistry.RegisterAll(typeof(MercHavocPlugin).Assembly, logger);

        if (failures == 0)
            logger.Info($"{MyPluginInfo.PLUGIN_NAME} loaded");
        else
            logger.Error($"{MyPluginInfo.PLUGIN_NAME} loaded with {failures} patching failure(s); affected features are unavailable");
    }
}
