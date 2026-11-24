using BepInEx;
using HarmonyLib;
using MercHavoc.Common;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Patching;
using MercHavoc.ModMenu.Model;
using MercHavoc.ModMenu.UI;

namespace MercHavoc.ModMenu;

/// <summary>
///     BepInEx entry point for MercHavoc.ModMenu. Adds the Mods button to the title screen and the escape menu; patches
///     nothing and needs no other MercHavoc plugin but Common.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class ModMenuPlugin : BaseUnityPlugin
{
    /// <summary>Plugin GUID, for <see cref="BepInDependency" /> declarations.</summary>
    public const string Guid = MyPluginInfo.PLUGIN_GUID;

    /// <summary>The switches mods have registered, or null before the plugin started.</summary>
    internal static ModSwitches? Switches { get; private set; }

    private void Awake()
    {
        ILogger logger = new BepInExLoggerAdapter(Logger);
        Switches = new ModSwitches(Config, logger);
        Patcher.ApplyPatches(typeof(ModMenuPlugin).Assembly, new Harmony(Guid), logger);
        ModsButtons.Create(logger);
        logger.Info($"{MyPluginInfo.PLUGIN_NAME} loaded");
    }
}
