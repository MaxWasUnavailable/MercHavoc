using BepInEx;
using MercHavoc.Common;

namespace MercHavoc.DevTools;

/// <summary>
///     BepInEx entry point for MercHavoc.DevTools, the home of the debug command channel.
/// </summary>
[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
[BepInDependency(CommonPlugin.Guid)]
[BepInProcess("MechHavoc.exe")]
public sealed class DevToolsPlugin : BaseUnityPlugin
{
}
