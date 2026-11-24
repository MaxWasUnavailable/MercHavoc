using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Plugins;

namespace MercHavoc.ModMenu.Model;

/// <summary>An installed mod as the menu lists it.</summary>
internal sealed class Mod(InstalledPlugin plugin)
{
    /// <summary>Its GUID, or null for one that was left out.</summary>
    public string? Guid { get; } = plugin.Guid;

    /// <summary>Its name.</summary>
    public string Name { get; } = PlainText.Line(plugin.Name, 48) is { Length: > 0 } name ? name : PlainText.Line(plugin.Guid, 48);

    /// <summary>Its version.</summary>
    public string Version { get; } = PlainText.Line(plugin.Version, 24);

    /// <summary>True if it wasn't loaded.</summary>
    public bool Failed { get; } = !plugin.Loaded;

    /// <summary>BepInEx's message about it, or empty.</summary>
    public string Problem { get; } = PlainText.Block(plugin.Problem);

    /// <summary>The mods of <paramref name="plugins" /> by name.</summary>
    public static IReadOnlyList<Mod> List(IEnumerable<InstalledPlugin> plugins) =>
        plugins.Select(plugin => new Mod(plugin))
            .OrderBy(mod => mod.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(mod => mod.Guid, StringComparer.Ordinal)
            .ToList();

    /// <summary>True if its name or GUID holds <paramref name="search" />.</summary>
    public bool Matches(string search) =>
        Name.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 || Guid?.IndexOf(search.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;
}
