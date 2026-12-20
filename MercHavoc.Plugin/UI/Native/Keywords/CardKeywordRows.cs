using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Plugin.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>
///     The card keywords on the game's stat rows (<see cref="CardKeywordLines" />), wherever an item's extra properties
///     are listed: a row whose name has a keyword gets a dotted underline under the name, which shows the keyword's
///     tooltip under the pointer. A card the pointer can't reach (a hover card, the vehicle builder's item panel) shows its
///     rule keywords' tooltips under it (<see cref="KeywordStack" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._itemPropertyTypeData))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._nameText))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._content))]
internal static class CardKeywordRows
{
    /// <summary>The self-check feature of the card keywords.</summary>
    public const string FeatureName = "Card keywords";

    private static Sprite? _dots;

    /// <summary>Puts the keywords of <paramref name="item" /> on the rows <paramref name="list" /> has just built for it.</summary>
    public static void Decorate(ItemPropertiesList list, ItemData item)
    {
        var content = list.ContentList != null ? list.ContentList : list.transform;
        foreach (var row in content.GetComponentsInChildren<ItemPropertyCardHandler>(true))
        {
            // The game destroys the last item's rows at the end of the frame only; they are decorated already.
            if (row._nameText == null || row._nameText.GetComponent<KeywordHover>() != null)
                continue;
            if (CardKeywordLines.NameOf(row._itemPropertyTypeData) is { } keyword)
                Underline(row._nameText, keyword);
        }

        if (Unreachable(list) is { } card)
            KeywordStack.Show(card, (item.Properties ?? []).Select(p => p == null || !CardKeywordLines.IsRule(p.PropertyTypeData) ? null : CardKeywordLines.NameOf(p.PropertyTypeData))
                .Where(keyword => keyword != null).Select(keyword => keyword!).Distinct().ToList());
    }

    // The card a list is on when the pointer can't reach it: the hover card, or the vehicle builder's item panel, which
    // closes as the pointer leaves the item it shows.
    private static RectTransform? Unreachable(ItemPropertiesList list)
    {
        var hoverCard = list.GetComponentInParent<HoverCardWindow>();
        if (hoverCard != null)
            return (RectTransform)hoverCard.transform;
        var panel = list.GetComponentInParent<ItemInformationPanel>();
        if (panel == null || !panel.enabled || panel._content == null)
            return null;
        // The panel's content fills the builder, and its window is a point at the card's top; the card is the window's
        // part that holds the list.
        var card = list.transform;
        while (card.parent != null && card.parent.parent != panel._content.transform)
            card = card.parent;
        return card.parent == null ? null : (RectTransform)card;
    }

    // A dotted line under the name's text, which shows the keyword's tooltip under the pointer.
    private static void Underline(TMP_Text name, KeywordText keyword)
    {
        name.raycastTarget = true;
        var size = name.GetPreferredValues(name.text);
        var rect = (RectTransform)new GameObject("MercHavoc.KeywordUnderline", typeof(RectTransform)) { layer = name.gameObject.layer }.transform;
        rect.SetParent(name.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(name.margin.x, -size.y / 2f);
        rect.sizeDelta = new Vector2(Mathf.Min(size.x, ((RectTransform)name.transform).rect.width), 2f);
        var dots = rect.gameObject.AddComponent<Image>();
        dots.sprite = Dots();
        dots.type = Image.Type.Tiled;
        dots.pixelsPerUnitMultiplier = 0.5f;
        dots.color = name.color;
        dots.raycastTarget = false;
        KeywordHover.Attach(name.gameObject, keyword);
    }

    // Two pixels on, two off.
    private static Sprite Dots()
    {
        if (_dots != null)
            return _dots;
        var texture = new Texture2D(4, 1, TextureFormat.RGBA32, false)
        {
            name = "MercHavoc.Dots", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        texture.SetPixels([Color.white, Color.white, Color.clear, Color.clear]);
        texture.Apply();
        _dots = Sprite.Create(texture, new Rect(0, 0, 4, 1), new Vector2(0.5f, 0.5f), 100f);
        _dots.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return _dots;
    }
}
