using System.Collections.Generic;
using MercHavoc.Common.Commands;

namespace MercHavoc.Plugin.Commands;

internal sealed class MercInfoCommand : ICommand
{
    public string Name => "merc-info";

    public string Usage => "";

    public string Description => "Shows the MercHavoc game mode's name and version.";

    public string Execute(IReadOnlyList<string> args) => $"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION}";
}
