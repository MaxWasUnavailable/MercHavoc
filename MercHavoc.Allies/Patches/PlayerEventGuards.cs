using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MercHavoc.Allies.Isolation;
using MercHavoc.Common.Requirements;

namespace MercHavoc.Allies.Patches;

/// <summary>
///     The prefix shared by the guards on the add accessors of the player-scoped static events (<see cref="PlayerEvents" />):
///     a handler of an allied unit is not added. Components subscribe in <c>OnEnable</c>, every time they are enabled,
///     and <c>P_WalkerMoveController</c> hides <c>P_MoveController.OnDisable</c>, so a disabled walker never unsubscribes;
///     refusing the subscription itself covers every case.
/// </summary>
internal static class PlayerEventGuard
{
    /// <summary>The subscriptions refused so far.</summary>
    internal static int Blocked { get; private set; }

    /// <summary>True if every guard is applied by <paramref name="harmony" />.</summary>
    internal static bool IsApplied(Harmony harmony) =>
        PlayerEvents.Sources.SelectMany(PlayerEvents.AddAccessors)
            .All(method => Harmony.GetPatchInfo(method)?.Prefixes.Any(prefix => prefix.owner == harmony.Id) == true);

    // Skipping prefix: replaces the subscription with nothing for an allied unit's handler.
    internal static bool Admit(object?[] args)
    {
        try
        {
            if (args.Length == 0 || !PlayerEvents.IsAllied(args[0] as Delegate))
                return true;
            Blocked++;
            return false;
        }
        catch (Exception e)
        {
            AlliedUnits.Logger.Error("Could not check a player event subscription", e);
            return true;
        }
    }
}

[HarmonyPatch(typeof(PlayerInputController))]
[Feature(AlliedUnits.FeatureName)]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnMove))]
[RequiresMember(typeof(PlayerInputController), nameof(PlayerInputController.OnShoot))]
internal static class PlayerInputControllerEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(PlayerInputController));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}

[HarmonyPatch(typeof(P_VehicleSpawner))]
[Feature(AlliedUnits.FeatureName)]
internal static class VehicleSpawnerEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(P_VehicleSpawner));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}

[HarmonyPatch(typeof(PlayerHealthManager))]
[Feature(AlliedUnits.FeatureName)]
[RequiresMember(typeof(PlayerHealthManager), nameof(PlayerHealthManager.OnPlayerDeath))]
internal static class PlayerHealthManagerEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(PlayerHealthManager));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}

[HarmonyPatch(typeof(PlayerHealthHandler))]
[Feature(AlliedUnits.FeatureName)]
internal static class PlayerHealthHandlerEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(PlayerHealthHandler));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}

[HarmonyPatch(typeof(PlayerWeaponGroupsHandler))]
[Feature(AlliedUnits.FeatureName)]
internal static class PlayerWeaponGroupsHandlerEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(PlayerWeaponGroupsHandler));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}

[HarmonyPatch(typeof(AmmoManager))]
[Feature(AlliedUnits.FeatureName)]
internal static class AmmoManagerEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(AmmoManager));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}

[HarmonyPatch(typeof(PlayerAmmoManager))]
[Feature(AlliedUnits.FeatureName)]
internal static class PlayerAmmoManagerEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(PlayerAmmoManager));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}

[HarmonyPatch(typeof(DebugButtons))]
[Feature(AlliedUnits.FeatureName)]
internal static class DebugButtonsEventGuard
{
    private static IEnumerable<MethodBase> TargetMethods() => PlayerEvents.AddAccessors(typeof(DebugButtons));

    private static bool Prefix(object?[] __args) => PlayerEventGuard.Admit(__args);
}
