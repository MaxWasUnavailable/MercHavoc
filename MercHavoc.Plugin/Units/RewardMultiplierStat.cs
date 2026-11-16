using System;
using System.Linq;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Hides a vehicle's vanilla reward multiplier stat in merc mode, where contracts set the pay, and the special
///     properties' sub-header when no other special property is left under it.
/// </summary>
internal static class RewardMultiplierStat
{
    /// <summary>Hides <paramref name="stat" />, and <paramref name="subheader" /> unless one of <paramref name="others" /> shows.</summary>
    public static void Hide(ItemPropertyCardHandler? stat, ItemPropertyCardHandler? subheader, params ItemPropertyCardHandler?[] others)
    {
        if (!MercMode.State.IsActive || stat == null || !stat.gameObject.activeSelf)
            return;

        try
        {
            stat.gameObject.SetActive(false);
            if (subheader != null)
                subheader.gameObject.SetActive(others.Any(other => other != null && other.gameObject.activeSelf));
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to hide the vehicle's reward multiplier", e);
        }
    }
}
