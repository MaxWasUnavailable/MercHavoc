using System;
using System.Linq;
using System.Reflection;
using MercHavoc.Common.Logging;

namespace MercHavoc.Common.Reflection;

/// <summary>Type discovery that survives types a game update broke.</summary>
public static class AssemblyTypes
{
    /// <summary>
    ///     Returns the assembly's types, skipping (and counting in <paramref name="failures" />) those that fail to load,
    ///     e.g. because they reference a game type removed by an update.
    /// </summary>
    public static Type[] Loadable(Assembly assembly, ILogger logger, ref int failures)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            foreach (var loaderException in e.LoaderExceptions.Where(ex => ex != null).Distinct())
            {
                failures++;
                logger.Error($"Failed to load a type: {loaderException!.Message}");
            }

            return e.Types.Where(t => t != null).Cast<Type>().ToArray();
        }
    }
}
