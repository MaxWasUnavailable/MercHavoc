using MercHavoc.Common.Requirements;
using UnityEngine;

namespace MercHavoc.Plugin.Units;

/// <summary>Hides the vehicle builder's support slots (<see cref="SupportSlotListHandler" />): there are no support items to fit.</summary>
[Feature(UnitBay.FeatureName)]
internal static class BuilderSupports
{
    /// <summary>Deactivates the support slot list.</summary>
    public static void Hide()
    {
        foreach (var slots in Object.FindObjectsByType<SupportSlotListHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            slots.gameObject.SetActive(false);
    }
}
