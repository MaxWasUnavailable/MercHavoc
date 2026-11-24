using System.IO;
using BepInEx;
using HarmonyLib;
using MercHavoc.Common;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Patching;
using MercHavoc.Damage.Hud;
using MercHavoc.Damage.Pictures;

namespace MercHavoc.Damage;

/// <summary>
///     BepInEx entry point for MercHavoc.Damage. Loads the section maps and applies the explosion hit filter; sections
///     are attached only through <see cref="SectionDamage.Attach" />, so vehicles nobody attaches sections to keep the
///     game's damage.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class DamagePlugin : BaseUnityPlugin
{
    /// <summary>Plugin GUID, for <see cref="BepInDependency" /> declarations.</summary>
    public const string Guid = MyPluginInfo.PLUGIN_GUID;

    private void Awake()
    {
        ILogger logger = new BepInExLoggerAdapter(Logger);
        var paperDoll = Config.Bind("Hud", "PaperDoll", true,
            "Show the weapon sections of the player's vehicle on its chassis picture in the mission HUD.");

        var failures = Patcher.ApplyPatches(typeof(DamagePlugin).Assembly, new Harmony(Guid), logger);
        CommandRegistry.RegisterAll(typeof(DamagePlugin).Assembly, logger);
        var folder = Path.GetDirectoryName(Info.Location)!;
        SectionMaps.Load(logger, Path.Combine(folder, SectionMaps.FileName));
        SectionPictures.Load(logger, Path.Combine(folder, SectionPictures.FileName));
        SectionDamage.Initialize(logger);
        SectionHud.Configured = paperDoll.Value;
        paperDoll.SettingChanged += (_, _) => SectionHud.Configured = paperDoll.Value;
        DamageRuntime.Create();

        if (failures == 0)
            logger.Info($"{MyPluginInfo.PLUGIN_NAME} loaded");
        else
            logger.Error($"{MyPluginInfo.PLUGIN_NAME} loaded with {failures} patching failure(s); affected features are unavailable");
    }
}
