using System;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Factions;
using MercHavoc.Core.Text;
using MercHavoc.Plugin.UI.Native.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     An offer on the strategic map: its employer's emblem, difficulty and pay in a box, with a stem to a mark at the place it
///     is played. One with allies has the target's emblem as well, and stripes of both sides along its top.
/// </summary>
internal sealed class OfferPin
{
    /// <summary>The height of a pin's box.</summary>
    public const float Height = 37.5f;

    private const float Border = 2.25f;
    private const float ChipSide = Height - 2f * Border;
    private const float BandHeight = 7.5f;
    private const float TextGap = 9f;
    private const float FontSize = 18f;
    private const float StemWidth = 2f;
    private const float MarkSide = 10f;
    private const float InnerMarkSide = 5.5f;
    private const float DimmedAlpha = 0.3f;

    private readonly CanvasGroup _group;
    private readonly MapBox _box;
    private readonly RectTransform _stem;
    private readonly Image _mark;

    /// <summary>Adds the pin of <paramref name="contract" />, played at <paramref name="at" />, to <paramref name="parent" />, without a place for its box yet; a click runs <paramref name="onClick" />.</summary>
    public OfferPin(LocationNote template, Transform parent, Contract contract, MapPoint at, Action onClick)
    {
        Contract = contract;
        At = at;
        var root = new GameObject($"MercHavoc.OfferPin {contract.Name}", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        _group = root.gameObject.AddComponent<CanvasGroup>();

        _stem = NativeWidgets.Fill(root, "MercHavoc.Stem", Color.white);
        Diamond(root, MarkSide).color = Color.white;
        _mark = Diamond(root, InnerMarkSide);

        var difficulty = OfferRow.DifficultyChip(contract);
        _box = MapBox.Create(template, root, "MercHavoc.OfferBox", $"{difficulty}  {Formats.Amount(contract.Pay)}", OfferRow.Fill, Color.white);
        _box.Text.fontSize = FontSize;
        TextChips.Attach(_box.Text);
        if (_box.Frame != null)
            _box.Frame.color = Color.white;
        _box.Button.onClick.AddListener(() => onClick());
        // Reached from the list, which has a row for each pin.
        _box.Button.navigation = new Navigation { mode = Navigation.Mode.None };
        var employer = HolderLook.FactionOf(contract.EmployerId);
        HolderLook.Chip(_box.Content, employer, new Vector2(Border, Border), ChipSide);
        var left = Border + ChipSide;
        if (contract.Allies != null)
        {
            var target = HolderLook.FactionOf(contract.TargetId);
            HolderLook.Chip(_box.Content, target, new Vector2(left, Border), ChipSide);
            left += ChipSide;
            Band(employer, target);
        }

        var text = Mathf.Ceil(_box.Text.preferredWidth);
        HolderLook.Place(_box.Text.rectTransform, new Vector2(left + TextGap, 0f), new Vector2(text, Height));
        Width = left + TextGap + text + TextGap;
        Show(null);
    }

    // The stripes of both sides on the box's upper edge.
    private void Band(Faction? employer, Faction? target)
    {
        var band = NativeWidgets.Fill(_box.Rect, "MercHavoc.Band", Color.white);
        band.anchorMin = Vector2.up;
        band.anchorMax = Vector2.one;
        band.pivot = new Vector2(0.5f, 0f);
        band.offsetMin = Vector2.zero;
        band.offsetMax = new Vector2(0f, BandHeight);
        HolderLook.Stripes(band, employer, target);
    }

    /// <summary>The contract it is for.</summary>
    public Contract Contract { get; }

    /// <summary>The place it points at.</summary>
    public MapPoint At { get; }

    /// <summary>The width of its box.</summary>
    public float Width { get; }

    /// <summary>What its box covers.</summary>
    public MapArea Box { get; private set; } = new(default, default);

    /// <summary>Puts its box on <paramref name="box" />, with the stem from its nearer edge to its place.</summary>
    public void Place(MapArea box)
    {
        Box = box;
        _box.Place(Vector2.zero, new Vector2((float)box.Center.X, (float)box.Center.Y), new Vector2(Width, Height));
        var edge = box.Center.Y > At.Y ? box.Min.Y : box.Max.Y;
        _stem.anchorMin = _stem.anchorMax = Vector2.zero;
        _stem.anchoredPosition = new Vector2((float)At.X, (float)(At.Y + edge) / 2f);
        _stem.sizeDelta = new Vector2(StemWidth, Mathf.Abs((float)(At.Y - edge)));
    }

    /// <summary>Shows it for a map on which the contract with the id <paramref name="selected" /> is selected, or none: its own in amber, any other dimmed.</summary>
    public void Show(string? selected)
    {
        var mine = selected == Contract.Id;
        _group.alpha = selected == null || mine ? 1f : DimmedAlpha;
        _box.Fill = _mark.color = mine ? NativeWidgets.SelectedColor : OfferRow.Fill;
        _box.Text.color = mine ? OfferRow.SelectedInk : Color.white;
        if (mine)
            _group.transform.SetAsLastSibling();
    }

    private Image Diamond(Transform parent, float side)
    {
        var rect = NativeWidgets.Fill(parent, "MercHavoc.Mark", Color.white);
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.anchoredPosition = new Vector2((float)At.X, (float)At.Y);
        rect.sizeDelta = new Vector2(side, side);
        rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        return rect.GetComponent<Image>();
    }
}
