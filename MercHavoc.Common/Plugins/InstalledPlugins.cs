using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx.Bootstrap;

namespace MercHavoc.Common.Plugins;

/// <summary>
///     The BepInEx plugins of this install: those loaded, and those BepInEx left out, known from its messages
///     (<see cref="Chainloader.DependencyErrors" />: missing dependencies, incompatibilities). Complete once the
///     chainloader has finished. A plugin whose code couldn't be loaded is in neither list, only in the log.
/// </summary>
public static class InstalledPlugins
{
    // BepInEx names the plugin of a message as "[Name 1.2.3]".
    private static readonly Regex Subject = new(@"\[(?<name>.+) (?<version>\d+(?:\.\d+){1,3})\] (?:because|targets)", RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>The plugins, loaded ones first, in load order.</summary>
    public static IReadOnlyList<InstalledPlugin> All() =>
        From(Chainloader.PluginInfos.Values.Select(info => (info.Metadata.GUID, info.Metadata.Name, info.Metadata.Version.ToString())), Chainloader.DependencyErrors);

    /// <summary>The plugins of <paramref name="loaded" />, and the others <paramref name="errors" /> are about.</summary>
    internal static IReadOnlyList<InstalledPlugin> From(IEnumerable<(string Guid, string Name, string Version)> loaded, IEnumerable<string> errors)
    {
        var problems = errors
            .Select(error => (Match: Subject.Match(error), Text: error))
            .GroupBy(error => error.Match.Success ? (error.Match.Groups["name"].Value, error.Match.Groups["version"].Value) : (error.Text, ""))
            .ToDictionary(group => group.Key, group => string.Join("\n", group.Select(error => error.Text).Distinct()));
        var plugins = new List<InstalledPlugin>();
        foreach (var (guid, name, version) in loaded)
        {
            plugins.Add(new InstalledPlugin(guid, name, version, true, problems.TryGetValue((name, version), out var problem) ? problem : null));
            problems.Remove((name, version));
        }

        plugins.AddRange(problems.Select(left => new InstalledPlugin(null, left.Key.Item2.Length > 0 ? left.Key.Item1 : "Unknown plugin", left.Key.Item2, false, left.Value)));
        return plugins;
    }
}
