using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using MercHavoc.Plugin.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>
///     The card keywords on the game's stat rows (<see cref="CardKeywordLines" />), wherever an item's extra properties
///     are listed: the keyword row shows a chip per keyword, which shows its tooltip under the pointer, and a row whose
///     name has a keyword gets a dotted underline and the same tooltip. A card the pointer can't reach (a hover card, the
///     vehicle builder's item panel) shows its keywords' tooltips under it (<see cref="KeywordStack" />).
/// </summary>
[Feature(FeatureName)]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._itemPropertyTypeData))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._nameText))]
[RequiresMember(typeof(ItemPropertyCardHandler), nameof(ItemPropertyCardHandler._valueText))]
[RequiresMember(typeof(ItemInformationPanel), nameof(ItemInformationPanel._content))]
internal static class CardKeywordRows
{
    /// <summary>The self-check feature of the card keywords.</summary>
    public const string FeatureName = "Card keywords";

    private const string LineName = "MercHavoc.Keywords";
    private const float ChipSpacing = 8f;
    private const int ChipPadding = 6;
    private const int LineInset = 2;
    private static readonly Color HoveredTextColor = new(0.15f, 0.15f, 0.15f);

    private static Sprite? _dots;

    /// <summary>Puts the keywords of <paramref name="item" /> on the rows <paramref name="list" /> has just built for it.</summary>
    public static void Decorate(ItemPropertiesList list, ItemData item)
    {
        var content = list.ContentList != null ? list.ContentList : list.transform;
        foreach (var row in content.GetComponentsInChildren<ItemPropertyCardHandler>(true))
        {
            // The game destroys the last item's rows at the end of the frame only; they are decorated already.
            if (row._nameText == null || row._nameText.GetComponent<KeywordHover>() != null || row._nameText.transform.parent.Find(LineName) != null)
                continue;
            if (CardKeywordLines.LineOf(row._itemPropertyTypeData) is { } keywords)
                Chips(row, keywords);
            else if (CardKeywordLines.NameOf(row._itemPropertyTypeData) is { } keyword)
                Underline(row._nameText, keyword);
        }

        if (Unreachable(list) is { } card)
            KeywordStack.Show(card, (item.Properties ?? []).Select(p => p == null ? null : CardKeywordLines.LineOf(p.PropertyTypeData))
                .FirstOrDefault(line => line != null) ?? []);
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

    // The row's name and value give way to a chip per keyword, in the name's place and running on past it.
    private static void Chips(ItemPropertyCardHandler row, IReadOnlyList<KeywordText> keywords)
    {
        var name = row._nameText;
        name.text = "";
        if (row._valueText != null)
            row._valueText.text = "";
        var column = name.transform.parent;
        var separator = column.Find("BorderImage");
        if (separator != null)
            separator.gameObject.SetActive(false);

        var line = (RectTransform)new GameObject(LineName, typeof(RectTransform)) { layer = name.gameObject.layer }.transform;
        line.SetParent(column, false);
        var nameRect = (RectTransform)name.transform;
        line.anchorMin = nameRect.anchorMin;
        line.anchorMax = nameRect.anchorMax;
        line.pivot = nameRect.pivot;
        line.offsetMin = nameRect.offsetMin;
        line.offsetMax = nameRect.offsetMax;
        var group = line.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.spacing = ChipSpacing;
        group.padding = new RectOffset(0, 0, LineInset, LineInset);
        group.childAlignment = TextAnchor.MiddleLeft;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = false;
        group.childForceExpandHeight = true;

        var border = row.transform.Find("Border");
        var image = border == null ? null : border.GetComponent<Image>();
        var borderSprite = image == null ? null : image.sprite;
        foreach (var keyword in keywords)
            Chip(line, name, borderSprite, keyword);
    }

    // A box with the keyword's name, filled in the accent colour while the pointer is over it.
    private static void Chip(Transform line, TMP_Text nameTemplate, Sprite? borderSprite, KeywordText keyword)
    {
        var chip = new GameObject($"MercHavoc.Keyword {keyword.Name}", typeof(RectTransform)) { layer = line.gameObject.layer };
        chip.transform.SetParent(line, false);
        var fill = chip.AddComponent<Image>();
        fill.color = Color.clear;
        var size = NativeWidgets.Layout(fill);
        size.flexibleWidth = size.flexibleHeight = 0f;
        var group = chip.AddComponent<HorizontalLayoutGroup>();
        group.padding = new RectOffset(ChipPadding, ChipPadding, 0, 0);
        group.childAlignment = TextAnchor.MiddleCenter;
        group.childControlWidth = group.childControlHeight = true;

        if (borderSprite != null)
        {
            var frame = (RectTransform)new GameObject("Border", typeof(RectTransform)) { layer = chip.layer }.transform;
            frame.SetParent(chip.transform, false);
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.offsetMin = frame.offsetMax = Vector2.zero;
            NativeWidgets.Layout(frame).ignoreLayout = true;
            var image = frame.gameObject.AddComponent<Image>();
            image.sprite = borderSprite;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
        }

        var label = NativeClone.Instantiate(nameTemplate.gameObject, chip.transform, "Label").GetComponent<TMP_Text>();
        label.text = keyword.Name;
        label.alignment = TextAlignmentOptions.Midline;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.margin = Vector4.zero;
        label.raycastTarget = false;
        // The line is as narrow as the name column; its chips run on past it at their full width.
        size.minWidth = label.GetPreferredValues(keyword.Name).x + 2 * ChipPadding;
        var textColor = label.color;
        KeywordHover.Attach(chip, keyword, hovered =>
        {
            fill.color = hovered ? NativeWidgets.SelectedColor : Color.clear;
            label.color = hovered ? HoveredTextColor : textColor;
        });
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
        KeywordHover.Attach(name.gameObject, keyword, below: true);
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
