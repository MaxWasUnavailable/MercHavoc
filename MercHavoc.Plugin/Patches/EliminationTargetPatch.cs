using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Makes elimination objectives count the target units of the running contract's force (<see cref="ForceDirector.Targets" />)
///     instead of the game's elimination score. <see cref="EliminationTarget.Progress" /> and
///     <see cref="EliminationTarget.Quota" /> hold the targets destroyed and fielded, which <see cref="MissionObjective" />
///     sums into the HUD counter (<see cref="MissionObjective.ObjectiveCompletion" /> / <see cref="MissionObjective.ObjectiveCount" />),
///     and the target completes once every fielded target is destroyed.
/// </summary>
[HarmonyPatch(typeof(EliminationTarget))]
[Feature(ForceDirector.FeatureName)]
[RequiresMember(typeof(EliminationTarget), nameof(EliminationTarget.Progress))]
[RequiresMember(typeof(EliminationTarget), nameof(EliminationTarget.Quota))]
[RequiresMember(typeof(ObjectiveTarget), nameof(ObjectiveTarget.OnTargetComplete))]
internal static class EliminationTargetPatch
{
    private static bool _failed;

    // Skipping prefix: the force's targets replace the score, so the scores of destroyed units don't count.
    [HarmonyPatch(nameof(EliminationTarget.HandleScoring))]
    [HarmonyPrefix]
    private static bool HandleScoringPrefix() => Targets() == null;

    // Skipping prefix: progress and completion come from the force's targets.
    [HarmonyPatch(nameof(EliminationTarget.CheckTarget))]
    [HarmonyPrefix]
    private static bool CheckTargetPrefix(EliminationTarget __instance)
    {
        if (Targets() is not { } targets)
            return true;
        __instance.Progress = targets.Destroyed;
        __instance.Quota = targets.Total;
        if (targets.Eliminated)
            __instance.OnTargetComplete();
        return false;
    }

    private static ForceTargets? Targets()
    {
        try
        {
            return MercMode.State.IsActive ? ForceDirector.Targets : null;
        }
        catch (Exception e)
        {
            if (!_failed)
                MercHavocPlugin.Log.Error("Failed to read the contract force's targets; elimination counts the game's score", e);
            _failed = true;
            return null;
        }
    }
}
