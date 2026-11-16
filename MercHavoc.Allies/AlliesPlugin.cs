using BepInEx;
using HarmonyLib;
using MercHavoc.Common;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Patching;

namespace MercHavoc.Allies;

/// <summary>BepInEx entry point for MercHavoc.Allies: applies the isolation patches and registers the <c>ally</c> and <c>foe</c> commands.</summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class AlliesPlugin : BaseUnityPlugin
{
    /// <summary>Plugin GUID, for <see cref="BepInDependency" /> declarations.</summary>
    public const string Guid = MyPluginInfo.PLUGIN_GUID;

    private void Awake()
    {
        ILogger logger = new BepInExLoggerAdapter(Logger);
        var harmony = new Harmony(Guid);
        var failures = Patcher.ApplyPatches(typeof(AlliesPlugin).Assembly, harmony, logger);
        if (failures > 0)
            logger.Error($"{failures} Allies patch class(es) were not applied; affected features are unavailable");

        AiVehicles.Initialize(logger, harmony);
        CommandRegistry.RegisterAll(typeof(AlliesPlugin).Assembly, logger);
    }
}
