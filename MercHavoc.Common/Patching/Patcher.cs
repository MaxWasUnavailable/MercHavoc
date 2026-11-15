using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MercHavoc.Common.Logging;

namespace MercHavoc.Common.Patching;

/// <summary>
///     Applies every <see cref="HarmonyPatch" /> class in an assembly individually, so one broken patch
///     (typically after a game update) is reported instead of aborting the rest.
/// </summary>
public static class Patcher
{
    /// <summary>
    ///     Applies all patch classes in <paramref name="assembly" /> with the caller's <paramref name="harmony" />
    ///     instance and returns the number that failed, including patch types that could not be loaded.
    /// </summary>
    public static int ApplyPatches(Assembly assembly, Harmony harmony, ILogger logger)
    {
        var failures = 0;

        foreach (var patchType in LoadableTypes(assembly, logger, ref failures).Where(IsPatchClass))
            try
            {
                new PatchClassProcessor(harmony, patchType).Patch();
                logger.Debug($"Applied patches in {patchType.FullName}");
            }
            catch (Exception e)
            {
                failures++;
                logger.Error($"Failed to apply patches in {patchType.FullName}", e);
            }

        return failures;
    }

    private static bool IsPatchClass(Type type) => type.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0;

    /// <summary>
    ///     Returns the assembly's types, skipping (and counting) those that fail to load, e.g. because they reference
    ///     a game type removed by an update.
    /// </summary>
    private static IEnumerable<Type> LoadableTypes(Assembly assembly, ILogger logger, ref int failures)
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
