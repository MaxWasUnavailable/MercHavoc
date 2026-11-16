using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Commands;
using MercHavoc.Plugin.UI.Native;

namespace MercHavoc.Plugin.Commands;

/// <summary>The <c>merc tab</c> subcommand: shows a main game menu tab (and sub-page) the way its toggle does, or the widget kit's sample page.</summary>
internal static class TabCommand
{
    public const string Usage = "tab <map|hub|bay> [<sub-page>] | tab sample";

    public static string Execute(IReadOnlyList<string> args)
    {
        var name = args.Count > 1 ? args[1].ToLowerInvariant() : "";
        if (name == "sample" && args.Count == 2)
        {
            MenuTabs.ShowSample();
            return $"Showing the widget kit sample in the {MenuTabs.Title(MenuTabs.Shown!.Value)} tab";
        }

        if (int.TryParse(name, out _) || !Enum.TryParse<MenuTab>(name, true, out var tab))
            throw new CommandException($"Usage: merc {Usage}");

        var subPage = args.Count > 2 ? string.Join(" ", args.Skip(2)) : null;
        MenuTabs.Select(tab, subPage);
        return $"Showing the {MenuTabs.Title(tab)} tab{(subPage == null ? "" : $", sub-page '{subPage}'")}";
    }
}
