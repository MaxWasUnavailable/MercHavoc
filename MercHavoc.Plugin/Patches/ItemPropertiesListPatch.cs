using System;
using HarmonyLib;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.UI.Native.Keywords;

namespace MercHavoc.Plugin.Patches;

/// <summary>Puts the card keywords on the stat rows a property list builds (<see cref="CardKeywordRows" />).</summary>
[HarmonyPatch(typeof(ItemPropertiesList), nameof(ItemPropertiesList.BuildList))]
[Feature(CardKeywordRows.FeatureName)]
internal static class ItemPropertiesListPatch
{
    [HarmonyPostfix]
    private static void BuildListPostfix(ItemPropertiesList __instance, ItemData itemData)
    {
        try
        {
            CardKeywordRows.Decorate(__instance, itemData);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Failed to put the card keywords on the stat rows of {itemData.ItemName}; the rows show the keywords' names", e);
        }
    }
}
