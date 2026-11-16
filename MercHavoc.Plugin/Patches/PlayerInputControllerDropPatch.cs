using System.Linq;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;

namespace MercHavoc.Plugin.Patches;

/// <summary>Holds the player's move, fire and support input while the main unit is in its drop pod (<see cref="SquadDrop" />).</summary>
[HarmonyPatch(typeof(PlayerInputController))]
[Feature(SquadDrop.FeatureName)]
internal static class PlayerInputControllerDropPatch
{
    /// <summary>True if <paramref name="harmony" /> holds the input: every prefix of this class is applied.</summary>
    internal static bool IsApplied(Harmony harmony) =>
        new[]
        {
            nameof(PlayerInputController.CheckMove), nameof(PlayerInputController.CheckShootingGroups),
            nameof(PlayerInputController.CheckUtilityGroups)
        }.All(method => Harmony.GetPatchInfo(AccessTools.Method(typeof(PlayerInputController), method)) is { } info &&
                        info.Prefixes.Any(prefix => prefix.owner == harmony.Id && prefix.PatchMethod.DeclaringType == typeof(PlayerInputControllerDropPatch)));

    // Skipping prefixes: the unit is hidden in its pod, so it neither moves, fires nor calls a support until it is out.
    [HarmonyPatch(nameof(PlayerInputController.CheckMove))]
    [HarmonyPrefix]
    private static bool CheckMovePrefix() => Admits();

    [HarmonyPatch(nameof(PlayerInputController.CheckShootingGroups))]
    [HarmonyPrefix]
    private static bool CheckShootingGroupsPrefix() => Admits();

    [HarmonyPatch(nameof(PlayerInputController.CheckUtilityGroups))]
    [HarmonyPrefix]
    private static bool CheckUtilityGroupsPrefix() => Admits();

    private static bool Admits() => !MercMode.State.IsActive || !SquadDrop.HoldsInput;
}
