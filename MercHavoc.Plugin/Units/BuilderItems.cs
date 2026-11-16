using System;
using System.Collections.Generic;
using System.Linq;
using ManagerData;
using MercHavoc.Plugin.GameMode;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Narrows the items the vehicle builder's lists are built from (<see cref="ItemsData.UnlockedItems" />) to what
///     <see cref="UnitBay.Offers" /> allows, for the duration of one list build, and puts them back afterwards.
/// </summary>
internal static class BuilderItems
{
    public static List<ItemData>? Narrow(ItemsData? itemsData)
    {
        if (!MercMode.State.IsActive || itemsData == null || itemsData.UnlockedItems == null)
            return null;

        try
        {
            var offers = UnitBay.Offers();
            if (offers == null)
                return null;

            var all = itemsData.UnlockedItems;
            itemsData.UnlockedItems = all.Where(item => item != null && offers(item)).ToList();
            return all;
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to filter the vehicle builder's list by the outfit's stock; it lists every item", e);
            return null;
        }
    }

    public static void Restore(ItemsData? itemsData, List<ItemData>? all)
    {
        if (all != null && itemsData != null)
            itemsData.UnlockedItems = all;
    }
}
