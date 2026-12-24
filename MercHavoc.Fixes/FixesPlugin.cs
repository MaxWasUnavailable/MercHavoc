using BepInEx;
using HarmonyLib;
using MercHavoc.Common;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Patching;

namespace MercHavoc.Fixes;

/// <summary>
///     BepInEx entry point for MercHavoc.Fixes: fixes for issues of the base game, each a class and self-check feature of
///     its own. Needs no other MercHavoc plugin but Common.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class FixesPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        ILogger logger = new BepInExLoggerAdapter(Logger);
        Patcher.ApplyPatches(typeof(FixesPlugin).Assembly, new Harmony(MyPluginInfo.PLUGIN_GUID), logger);
        SubEmitterCollisionFix.Start(logger);
        LoadingWaitFix.Start(logger);
        logger.Info($"{MyPluginInfo.PLUGIN_NAME} loaded");
    }
}
