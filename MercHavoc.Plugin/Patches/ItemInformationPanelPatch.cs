using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI.Native;

namespace MercHavoc.Plugin.Patches;

/// <summary>Puts an item variant's changes on the rows of the vehicle builder's item card (<see cref="BuilderItemCard" />).</summary>
[HarmonyPatch(typeof(ItemInformationPanel), nameof(ItemInformationPanel.SetItemData))]
[Feature(BuilderItemCard.FeatureName)]
internal static class ItemInformationPanelPatch
{
    [HarmonyPostfix]
    private static void SetItemDataPostfix(ItemInformationPanel __instance, ItemData itemData)
    {
        try
        {
            BuilderItemCard.ShowChanges(__instance, itemData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Failed to put the changes of {itemData.ItemName} on its item card; the card shows the game's rows", e);
        }
    }
}
