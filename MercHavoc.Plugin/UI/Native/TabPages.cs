using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Reflection;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>The registered tab pages, at most one per tab.</summary>
internal static class TabPages
{
    private static readonly Dictionary<MenuTab, ITabPage> Registered = new();

    /// <summary>The page of <paramref name="tab" />, or null when none is registered.</summary>
    public static ITabPage? Of(MenuTab tab) => Registered.TryGetValue(tab, out var page) ? page : null;

    /// <summary>The registered pages, by tab.</summary>
    public static IEnumerable<ITabPage> All => Registered.OrderBy(p => p.Key).Select(p => p.Value);

    /// <summary>
    ///     Instantiates and registers every concrete <see cref="ITabPage" /> in <paramref name="assembly" /> whose feature
    ///     is enabled, logs the ones that fail or claim a tab already taken, and returns their number.
    /// </summary>
    internal static int RegisterAll(Assembly assembly, ILogger logger)
    {
        var failures = 0;
        foreach (var type in AssemblyTypes.Loadable(assembly, logger, ref failures).Where(IsPageClass))
        {
            if (!Features.IsEnabled(type))
            {
                logger.Warn($"Tab page {type.FullName} is left out: its feature is disabled");
                continue;
            }

            try
            {
                var page = (ITabPage)Activator.CreateInstance(type);
                if (Registered.TryGetValue(page.Tab, out var taken))
                {
                    failures++;
                    logger.Error($"Tab page {type.FullName} is left out: {taken.GetType().FullName} already fills the {page.Tab} tab");
                    continue;
                }

                Registered[page.Tab] = page;
            }
            catch (Exception e)
            {
                failures++;
                logger.Error($"Failed to register tab page {type.FullName}", e);
            }
        }

        return failures;
    }

    private static bool IsPageClass(Type type) =>
        typeof(ITabPage).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false } && type.GetConstructor(Type.EmptyTypes) != null;
}
