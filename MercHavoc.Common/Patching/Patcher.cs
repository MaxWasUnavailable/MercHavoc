using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Reflection;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Common.Patching;

/// <summary>
///     Applies every <see cref="HarmonyPatch" /> class in an assembly individually, so one broken patch
///     (typically after a game update) is reported instead of aborting the rest.
/// </summary>
public static class Patcher
{
    /// <summary>
    ///     Runs the startup <see cref="SelfCheck" /> over <paramref name="assembly" />, logs its report and publishes it to
    ///     <see cref="Features" />, then applies
    ///     the patch classes of every feature that passed with the caller's <paramref name="harmony" /> instance. Returns
    ///     the number of patch classes not applied, including those of disabled features and types that could not be
    ///     loaded.
    /// </summary>
    public static int ApplyPatches(Assembly assembly, Harmony harmony, ILogger logger)
    {
        var failures = 0;
        var types = AssemblyTypes.Loadable(assembly, logger, ref failures);

        var selfCheck = SelfCheck.Run(types);
        Features.Publish(assembly, selfCheck);
        if (selfCheck.AllPresent)
            logger.Info(selfCheck.Format(GameBuild.Guid));
        else
            logger.Error(selfCheck.Format(GameBuild.Guid));

        foreach (var patchType in types.Where(IsPatchClass))
        {
            if (!selfCheck.IsEnabled(patchType))
            {
                failures++;
                logger.Warn($"Skipped patches in {patchType.FullName}: feature '{SelfCheck.FeatureOf(patchType)}' is disabled");
                continue;
            }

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
        }

        return failures;
    }

    internal static bool IsPatchClass(Type type) => type.IsDefined(typeof(HarmonyPatch), true);
}
