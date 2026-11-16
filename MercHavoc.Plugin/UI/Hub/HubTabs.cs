using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Reflection;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Plugin.UI.Hub;

/// <summary>The outfit hub's registered tabs.</summary>
internal static class HubTabs
{
    private static readonly List<IHubTab> Registered = [];

    /// <summary>The registered tabs in tab-row order.</summary>
    public static IReadOnlyList<IHubTab> All { get; private set; } = [];

    /// <summary>Registers a tab and returns false if its title is already taken, keeping the first one.</summary>
    public static bool Register(IHubTab tab)
    {
        if (Registered.Any(t => string.Equals(t.Title, tab.Title, StringComparison.OrdinalIgnoreCase)))
            return false;

        Registered.Add(tab);
        All = Registered.OrderBy(t => t.Order).ThenBy(t => t.Title, StringComparer.OrdinalIgnoreCase).ToList();
        return true;
    }

    /// <summary>The tab titled <paramref name="title" /> (ignoring case), or null.</summary>
    public static IHubTab? Find(string title) => All.FirstOrDefault(t => string.Equals(t.Title, title, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     Instantiates and registers every concrete <see cref="IHubTab" /> in <paramref name="assembly" /> whose feature
    ///     is enabled, logs the ones that fail, and returns their number.
    /// </summary>
    internal static int RegisterAll(Assembly assembly, ILogger logger)
    {
        DebugState.Register("hub-tabs", () => All.Count == 0 ? "none" : string.Join(", ", All.Select(t => $"{t.Title} ({t.Order})")));

        var failures = 0;
        foreach (var type in AssemblyTypes.Loadable(assembly, logger, ref failures).Where(IsTabClass))
        {
            if (!Features.IsEnabled(type))
            {
                logger.Warn($"Hub tab {type.FullName} is left out: its feature is disabled");
                continue;
            }

            try
            {
                var tab = (IHubTab)Activator.CreateInstance(type);
                if (!Register(tab))
                {
                    failures++;
                    logger.Error($"Hub tab '{tab.Title}' from {type.FullName} is already registered");
                }
            }
            catch (Exception e)
            {
                failures++;
                logger.Error($"Failed to register hub tab {type.FullName}", e);
            }
        }

        return failures;
    }

    private static bool IsTabClass(Type type) =>
        typeof(IHubTab).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false } && type.GetConstructor(Type.EmptyTypes) != null;
}
