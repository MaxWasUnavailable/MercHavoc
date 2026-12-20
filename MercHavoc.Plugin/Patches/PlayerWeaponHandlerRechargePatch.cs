using Combat;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Items;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Tops a weapon with an <see cref="AutoloaderFeed" /> up at the feed's rate. The game's recharge gives a round back
///     every reload time over the magazine, so for the call the weapon's reload time is the feed's top-up time and the game's
///     own recharge runs as it is; every other weapon, and the reload of one fired dry, keep the reload time.
/// </summary>
[HarmonyPatch(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler.RechargeAmmo))]
[Feature(AutoloaderFeed.FeatureName)]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._rechargeOverTime))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._isReloading))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._currentAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._maxAmmo))]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._reloadTime))]
internal static class PlayerWeaponHandlerRechargePatch
{
    // The reload time the weapon had before the call, or null where it is left as it is (also where an earlier prefix threw).
    [HarmonyPrefix]
    private static void RechargeAmmoPrefix(PlayerWeaponHandler __instance, out float? __state)
    {
        __state = null;
        if (!__instance._rechargeOverTime || __instance._isReloading || __instance._currentAmmo >= __instance._maxAmmo ||
            !__instance.TryGetComponent<AutoloaderFeed>(out var feed))
            return;
        __state = __instance._reloadTime;
        __instance._reloadTime = feed.TopUpTime(__instance);
    }

    [HarmonyFinalizer]
    private static void RechargeAmmoFinalizer(PlayerWeaponHandler __instance, float? __state)
    {
        if (__state is { } reloadTime)
            __instance._reloadTime = reloadTime;
    }
}
