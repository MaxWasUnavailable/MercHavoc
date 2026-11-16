using System.Collections.Generic;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.Units;

/// <summary>
///     A vehicle builder slot card shown as locked: its buttons (the card layout shown and the hidden ones) are disabled,
///     and "LOCKED" closes the line of the item name shown, inside the name's rect, so it stays clear of what follows the
///     name (the mount type and size icons, a module's weight). The name keeps the rest of the line and ends in an
///     ellipsis if it is too long. <see cref="Release" /> puts the card back as it was.
/// </summary>
[Feature(UnitBay.FeatureName)]
[RequiresMember(typeof(ItemCardHandler), nameof(ItemCardHandler._localizeNameEvent))]
[RequiresMember(typeof(EquipmentItemCardHandler), nameof(EquipmentItemCardHandler._nameText))]
[RequiresMember(typeof(EquipmentItemCardHandler), nameof(EquipmentItemCardHandler._localizeNameEvent))]
internal sealed class LockedCard
{
    private const string LabelName = "MercHavoc.Locked";
    private const float LabelSize = 0.7f;

    private readonly Transform _card;
    private readonly Button[] _buttons;
    private readonly TMP_Text? _name;
    private readonly GameObject? _label;
    private readonly Vector4 _nameMargin;
    private readonly TextOverflowModes _nameOverflow;
    private readonly TextWrappingModes _nameWrapping;

    private LockedCard(Transform card)
    {
        _card = card;
        _buttons = card.GetComponentsInChildren<Button>(true);
        _name = NameText(card);
        if (_name == null)
            return;

        _nameMargin = _name.margin;
        _nameOverflow = _name.overflowMode;
        _nameWrapping = _name.textWrappingMode;
        var label = CreateLabel(_name, _nameMargin);
        _label = label.gameObject;
        _name.margin = _nameMargin + new Vector4(0, 0, label.rectTransform.sizeDelta.x + _name.fontSize * 0.5f, 0);
        _name.overflowMode = TextOverflowModes.Ellipsis;
        _name.textWrappingMode = TextWrappingModes.NoWrap;
    }

    /// <summary>Shows <paramref name="card" /> as locked.</summary>
    public static LockedCard Lock(Transform card)
    {
        var locked = new LockedCard(card);
        locked.Hold();
        return locked;
    }

    /// <summary>True while the item name it labels is still the one the card shows.</summary>
    public bool IsCurrent => _name == null || ActiveWithin(_name.transform, _card);

    /// <summary>Disables the card's buttons again, which the game enables whenever it sets the slot up.</summary>
    public void Hold()
    {
        foreach (var button in _buttons)
            if (button != null)
                button.interactable = false;
    }

    /// <summary>Puts the card back as it was: its buttons enabled, its name's line restored and the label gone.</summary>
    public void Release()
    {
        foreach (var button in _buttons)
            if (button != null)
                button.interactable = true;
        if (_label != null)
            Object.Destroy(_label);
        if (_name == null)
            return;
        _name.margin = _nameMargin;
        _name.overflowMode = _nameOverflow;
        _name.textWrappingMode = _nameWrapping;
    }

    // The label at the end of the name's rect, on the name's line: its vertical alignment and margins, at a smaller size.
    private static TextMeshProUGUI CreateLabel(TMP_Text name, Vector4 nameMargin)
    {
        var host = new GameObject(LabelName, typeof(RectTransform));
        host.transform.SetParent(name.transform, false);
        host.AddComponent<LayoutElement>().ignoreLayout = true;

        var label = host.AddComponent<TextMeshProUGUI>();
        label.font = name.font;
        label.fontSize = name.fontSize * LabelSize;
        label.color = name.color;
        label.horizontalAlignment = HorizontalAlignmentOptions.Right;
        label.verticalAlignment = name.verticalAlignment;
        label.margin = new Vector4(0, nameMargin.y, 0, nameMargin.w);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.text = "LOCKED";

        var rect = label.rectTransform;
        rect.anchorMin = new Vector2(1, 0);
        rect.anchorMax = new Vector2(1, 1);
        rect.pivot = new Vector2(1, 0.5f);
        rect.anchoredPosition = new Vector2(-nameMargin.z, 0);
        rect.sizeDelta = new Vector2(label.GetPreferredValues("LOCKED").x, 0);
        return label;
    }

    // The item name a slot card shows: a weapon or support card's equipment card, or a module card's item card.
    private static TMP_Text? NameText(Transform card)
    {
        foreach (var name in NameTexts(card))
            if (name != null && ActiveWithin(name.transform, card))
                return name;
        return null;
    }

    private static IEnumerable<TMP_Text?> NameTexts(Transform card)
    {
        foreach (var item in card.GetComponentsInChildren<EquipmentItemCardHandler>(true))
            yield return item._nameText != null ? item._nameText : Localized(item._localizeNameEvent);
        foreach (var item in card.GetComponentsInChildren<ItemCardHandler>(true))
            yield return Localized(item._localizeNameEvent);
    }

    private static TMP_Text? Localized(Component? localizer)
    {
        if (localizer == null)
            return null;
        var text = localizer.GetComponent<TMP_Text>();
        return text == null ? null : text;
    }

    // True if node is active as far up as root: shown whenever root is.
    private static bool ActiveWithin(Transform node, Transform root)
    {
        for (var current = node; current != null && current != root; current = current.parent)
            if (!current.gameObject.activeSelf)
                return false;
        return true;
    }
}
