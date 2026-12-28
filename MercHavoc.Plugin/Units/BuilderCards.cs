using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     Labels each card of the vehicle builder's weapon and module lists with how many of its item are left
///     to fit on the active unit ("×3", nothing for one; see <see cref="UnitBay.Available" />), right-aligned at four fifths of the
///     card's width, clear of the size pips and weight at its right edge; puts the cards of item variants after their base
///     item's; and hides the lists' category headers that the outfit's stock leaves without cards.
/// </summary>
[Feature(UnitBay.FeatureName)]
internal static class BuilderCards
{
    private const string LabelName = "MercHavoc.StockCount";
    private const float LabelRightEdge = 0.8f;

    /// <summary>Labels the cards <paramref name="list" /> holds; does nothing without an outfit.</summary>
    public static void Label(EquipmentItemListBuilder list)
    {
        if (list == null || list.ContentList == null)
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
                    SetLabel(card, Formats.Times(available(item.UnlockGuid)));
            }
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to label the vehicle builder's cards with stock counts", e);
        }
    }

    /// <summary>How many rows <paramref name="list" /> holds.</summary>
    public static int RowCount(EquipmentItemListBuilder list) => list == null || list.ContentList == null ? 0 : list.ContentList.childCount;

    /// <summary>
    ///     Puts the card of each item variant <paramref name="list" /> holds after its base item's card, by name; without
    ///     one it stays where the game sorts it. The first <paramref name="previousRows" /> rows are left out: the game
    ///     destroys them only at the end of the frame, and builds the list's rows after them.
    /// </summary>
    public static void GroupVariants(EquipmentItemListBuilder list, int previousRows)
    {
        if (list == null || list.ContentList == null)
            return;

        try
        {
            var cards = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            for (var row = previousRows; row < list.ContentList.childCount; row++)
            {
                var card = list.ContentList.GetChild(row);
                var item = Item(card);
                if (item != null)
                    cards[item.UnlockGuid] = card;
            }

            if (!cards.Keys.Any(ItemKey.IsKey))
                return;
            foreach (var variant in ItemVariants.All.OrderByDescending(variant => variant.Name, StringComparer.OrdinalIgnoreCase))
                if (cards.TryGetValue(variant.Key, out var card) && cards.TryGetValue(variant.Item, out var baseCard))
                    PlaceAfter(card, baseCard);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error("Failed to put the vehicle builder's item variants after their base items", e);
        }
    }

    /// <summary>
    ///     Hides each category header of <paramref name="list" /> that no item card follows before the next header or the
    ///     end. The list's previous rows, destroyed at the end of the frame, come first.
    /// </summary>
    public static void HideEmptyHeaders(EquipmentItemListBuilder list)
    {
        if (list == null || list.ContentList == null)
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

    // Taking out a card that comes before the other moves the other up by one.
    private static void PlaceAfter(Transform card, Transform other)
    {
        var index = other.GetSiblingIndex();
        card.SetSiblingIndex(card.GetSiblingIndex() < index ? index : index + 1);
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
