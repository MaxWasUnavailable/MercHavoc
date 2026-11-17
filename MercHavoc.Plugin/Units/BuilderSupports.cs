using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using UnityEngine;

namespace MercHavoc.Plugin.Units;

/// <summary>Hides the vehicle builder's support slots (<see cref="SupportSlotListHandler" />): merc mode has no support items to fit.</summary>
[Feature(UnitBay.FeatureName)]
internal static class BuilderSupports
{
    /// <summary>Deactivates the support slot list while an outfit is played.</summary>
    public static void Hide()
    {
        if (!MercMode.State.IsActive)
            return;

        foreach (var slots in Object.FindObjectsByType<SupportSlotListHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            slots.gameObject.SetActive(false);
    }
}
