using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Reflection;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Plugin.UI.Native.Hub;

/// <summary>Finds the Hub tab's sub-pages.</summary>
internal static class HubPages
{
    /// <summary>
    ///     Instantiates every concrete <see cref="IHubPage" /> in <paramref name="assembly" /> whose feature is enabled, in
    ///     side list order (by <see cref="IHubPage.Order" />, then title); one that fails or repeats a title is logged and
    ///     left out.
    /// </summary>
    public static IReadOnlyList<IHubPage> Find(Assembly assembly, ILogger logger)
    {
        var pages = new List<IHubPage>();
        var failures = 0;
        foreach (var type in AssemblyTypes.Loadable(assembly, logger, ref failures).Where(IsPageClass))
        {
            if (!Features.IsEnabled(type))
            {
                logger.Warn($"Hub page {type.FullName} is left out: its feature is disabled");
                continue;
            }

            try
            {
                var page = (IHubPage)Activator.CreateInstance(type);
                if (pages.Any(p => string.Equals(p.Title, page.Title, StringComparison.OrdinalIgnoreCase)))
                    logger.Error($"Hub page '{page.Title}' from {type.FullName} is left out: the title is taken");
                else
                    pages.Add(page);
            }
            catch (Exception e)
            {
                logger.Error($"Failed to create hub page {type.FullName}", e);
            }
        }

        return pages.OrderBy(p => p.Order).ThenBy(p => p.Title, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static bool IsPageClass(Type type) =>
        typeof(IHubPage).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false } && type.GetConstructor(Type.EmptyTypes) != null;
}
