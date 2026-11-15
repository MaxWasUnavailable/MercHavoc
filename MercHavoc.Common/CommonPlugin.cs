using BepInEx;

namespace MercHavoc.Common;

/// <summary>
///     BepInEx entry point for MercHavoc.Common, the shared library the other MercHavoc plugins depend on.
///     Applies no patches itself.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInProcess("MechHavoc.exe")]
public sealed class CommonPlugin : BaseUnityPlugin
{
    /// <summary>Plugin GUID, for <see cref="BepInDependency" /> declarations.</summary>
    public const string Guid = MyPluginInfo.PLUGIN_GUID;
}
