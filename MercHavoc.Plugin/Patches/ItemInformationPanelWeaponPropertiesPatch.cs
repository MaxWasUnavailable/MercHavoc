using Combat;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.Items;

namespace MercHavoc.Plugin.Patches;

/// <summary>
///     Shows the reload time on the item card of a weapon with an <see cref="AutoloaderFeed" />. The game's card shows a
///     recharging weapon's rate from its reload time; a feed tops up at a rate of its own, which its item variant's rows show,
///     and reloads dry in the reload time, so for the call the weapon counts as one that doesn't recharge.
/// </summary>
[HarmonyPatch(typeof(ItemInformationPanel_WeaponProperties), nameof(ItemInformationPanel_WeaponProperties.SetReloadProperty))]
[Feature(AutoloaderFeed.FeatureName)]
[RequiresMember(typeof(PlayerWeaponHandler), nameof(PlayerWeaponHandler._rechargeOverTime))]
internal static class ItemInformationPanelWeaponPropertiesPatch
{
    // True where the weapon was made to count as one that doesn't recharge.
    [HarmonyPrefix]
    private static void SetReloadPropertyPrefix(PlayerWeaponHandler playerWeaponHandler, out bool __state)
    {
        __state = playerWeaponHandler != null && playerWeaponHandler._rechargeOverTime && playerWeaponHandler.TryGetComponent<AutoloaderFeed>(out _);
        if (__state)
            playerWeaponHandler!._rechargeOverTime = false;
    }

    [HarmonyFinalizer]
    private static void SetReloadPropertyFinalizer(PlayerWeaponHandler playerWeaponHandler, bool __state)
    {
        if (__state)
            playerWeaponHandler._rechargeOverTime = true;
    }
}
