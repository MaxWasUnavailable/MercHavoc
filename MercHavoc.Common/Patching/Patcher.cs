using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Reflection;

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

        foreach (var patchType in AssemblyTypes.Loadable(assembly, logger, ref failures).Where(IsPatchClass))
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
}
