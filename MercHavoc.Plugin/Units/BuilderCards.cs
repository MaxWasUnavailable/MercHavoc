using System;
using MercHavoc.Common.Requirements;
using MercHavoc.Plugin.GameMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Labels each card of the vehicle builder's weapon, support and module lists with how many of its item are left
///     to fit on the selected unit ("×3", see <see cref="UnitBay.Available" />), right-aligned at four fifths of the
///     card's width, clear of the size pips and weight at its right edge; and hides the lists' category headers that
///     the outfit's stock leaves without cards.
/// </summary>
[Feature(UnitBay.FeatureName)]
internal static class BuilderCards
{
    private const string LabelName = "MercHavoc.StockCount";
    private const float LabelRightEdge = 0.8f;

    /// <summary>Labels the cards <paramref name="list" /> holds; does nothing outside merc mode.</summary>
    public static void Label(EquipmentItemListBuilder list)
    {
        if (!MercMode.State.IsActive || list == null || list.ContentList == null)
            return;

        try
        {
            var available = UnitBay.Available();
            if (available == null)
                return;

            foreach (Transform card in list.ContentList)
            {
                var item = Item(card);
                if (item != null)
                    SetLabel(card, $"×{available(item.UnlockGuid)}");
            }
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to label the vehicle builder's cards with stock counts", e);
        }
    }

    /// <summary>
    ///     Hides each category header of <paramref name="list" /> that no item card follows before the next header or the
    ///     end; does nothing outside merc mode. The list's previous rows, destroyed at the end of the frame, come first.
    /// </summary>
    public static void HideEmptyHeaders(EquipmentItemListBuilder list)
    {
        if (!MercMode.State.IsActive || list == null || list.ContentList == null)
            return;

        try
        {
            GameObject? header = null;
            foreach (Transform row in list.ContentList)
            {
                if (row.GetComponentInChildren<EquipmentListHeader>(true) != null)
                {
                    if (header != null)
                        header.SetActive(false);
                    header = row.gameObject;
                }
                else if (Item(row) != null)
                {
                    header = null;
                }
            }

            if (header != null)
                header.SetActive(false);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to hide the vehicle builder's empty category headers", e);
        }
    }

    private static ItemData? Item(Transform card)
    {
        var equipment = card.GetComponent<EquipmentCardHandler>();
        if (equipment != null)
            return equipment.EquipmentData;
        var module = card.GetComponent<ModuleCardHandler>();
        return module != null ? module.ModuleData : null;
    }

    private static void SetLabel(Transform card, string text)
    {
        var existing = card.Find(LabelName);
        var label = existing != null ? existing.GetComponent<TextMeshProUGUI>() : CreateLabel(card);
        if (label != null)
            label.text = text;
    }

    private static TextMeshProUGUI CreateLabel(Transform card)
    {
        var template = card.GetComponentInChildren<TextMeshProUGUI>(true);
        var host = new GameObject(LabelName, typeof(RectTransform));
        host.transform.SetParent(card, false);
        host.AddComponent<LayoutElement>().ignoreLayout = true;
        var rect = (RectTransform)host.transform;
        rect.anchorMin = new Vector2(LabelRightEdge, 0);
        rect.anchorMax = new Vector2(LabelRightEdge, 1);
        rect.pivot = new Vector2(1, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(120, 0);

        var label = host.AddComponent<TextMeshProUGUI>();
        if (template != null)
        {
            label.font = template.font;
            label.fontSize = template.fontSize;
            label.color = template.color;
        }

        label.alignment = TextAlignmentOptions.MidlineRight;
        label.raycastTarget = false;
        return label;
    }
}
