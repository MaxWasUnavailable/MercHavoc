using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     An item tile copied from the Engineering tab's list: the item's type colour and icon in the header strip, its
///     weapon size, and its preview, with a caption in a strip under the preview, which shrinks before it is cut off, an optional badge at the right of the
///     type colour strip and a selected state (a tint over the preview). The parts are found through the references of
///     the original's <see cref="UiResearchNoteHandler" /> before it is stripped. The whole card is one button, whose
///     hover and press tint darkens the card behind the preview.
/// </summary>
[Feature(MenuTabs.FeatureName)]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._typeIconHandler))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._itemPreviewImage))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._itemTypeColourImage))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._noteAvailableColourImage))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._availableColor))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._unlockedIndicator))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._canUnlockIndicator))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._hasEngineeringConnectionImage))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._engineeringIcon))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._weaponTypeListData))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._itemSizeIconPortable))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._itemSizeIconSmall))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._itemSizeIconMedium))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._itemSizeIconLarge))]
[RequiresMember(typeof(UiResearchNoteHandler), nameof(UiResearchNoteHandler._itemSizeIconTitan))]
internal sealed class NativeTile
{
    private const float CaptionSize = 14f;
    private const float SmallestCaption = 11f;
    private const float CaptionHeight = 20f;
    private const float PreviewInset = 4f;
    private const float BadgeSize = 14f;
    private const float BadgePadding = 3f;
    private const float SelectedAlpha = 0.3f;
    private const float WorkIconSize = 18f;
    private const float WorkSize = 14f;
    private const float FrameWidth = 4f;
    private const float DimmedAlpha = 0.45f;
    private const float StampSize = 16f;
    private const float StampBorder = 1.5f;
    private static readonly Color WorkBacking = new(0f, 0f, 0f, 0.6f);
    private static readonly Color TagBacking = new(0f, 0f, 0f, 0.85f);
    private static readonly Color EmptyStrip = new(0.3f, 0.3f, 0.3f);
    private static readonly Vector2 BottomRight = new(1f, 0f);
    private static readonly Vector2 TopLeft = new(0f, 1f);

    private readonly Image? _selection;
    private readonly Color _highlight;
    private readonly TMP_Text _badge;
    private readonly Color _badgeColor;
    private readonly NativeTemplates _templates;
    private readonly Transform _face;
    private GameObject? _frame;
    private RectTransform? _badgeBacking;

    private NativeTile(NativeTemplates templates, Transform face, GameObject gameObject, Button button, TMP_Text caption, TMP_Text badge, Image? preview,
        Image? selection, Color highlight)
    {
        _templates = templates;
        _face = face;
        GameObject = gameObject;
        Preview = preview;
        Button = button;
        Caption = caption;
        _badge = badge;
        _badgeColor = badge.color;
        _selection = selection;
        _highlight = highlight;
    }

    /// <summary>The tile's root object, laid out by its parent.</summary>
    public GameObject GameObject { get; }

    /// <summary>The button covering the tile; its label (for <c>ui click</c>) is the caption.</summary>
    public Button Button { get; }

    /// <summary>The caption under the preview.</summary>
    public TMP_Text Caption { get; }

    /// <summary>The image showing the item's preview, filling the card above the caption's strip; null if the card has none.</summary>
    public Image? Preview { get; }

    /// <summary>
    ///     Shows <paramref name="text" /> (a count, a condition) at the right of the type colour strip, in
    ///     <paramref name="color" /> on a dark backing or else in the tile's text colour, or nothing for null.
    /// </summary>
    public NativeTile Badge(string? text, Color? color = null)
    {
        _badge.text = text ?? "";
        _badge.color = color ?? _badgeColor;
        _badge.gameObject.SetActive(!string.IsNullOrEmpty(text));
        BackBadge(color != null && !string.IsNullOrEmpty(text));
        return this;
    }

    // Shows or hides the badge's backing, as wide as its text.
    private void BackBadge(bool shown)
    {
        if (_badgeBacking == null)
        {
            if (!shown)
                return;
            _badgeBacking = NativeWidgets.Fill(_badge.transform.parent, "MercHavoc.BadgeBacking", TagBacking);
            _badgeBacking.SetSiblingIndex(_badge.transform.GetSiblingIndex());
        }

        _badgeBacking.gameObject.SetActive(shown);
        if (!shown)
            return;
        var rect = _badge.rectTransform;
        _badgeBacking.anchorMin = new Vector2(rect.anchorMax.x, rect.anchorMin.y);
        _badgeBacking.anchorMax = rect.anchorMax;
        _badgeBacking.offsetMax = rect.offsetMax + new Vector2(BadgePadding, -2f);
        _badgeBacking.offsetMin = new Vector2(rect.offsetMax.x - _badge.GetPreferredValues(_badge.text).x - BadgePadding, rect.offsetMin.y + 2f);
    }

    /// <summary>
    ///     Shows <paramref name="icon" /> and <paramref name="text" /> over the lower right of the preview, above the
    ///     caption: the work indicator of a unit in work.
    /// </summary>
    public NativeTile Work(Sprite icon, string text) => Note(icon, text, BottomRight, WorkBacking);

    /// <summary>Shows <paramref name="text" /> over the lower right of the preview, above the caption, in the work indicator's place, or nothing if it is empty.</summary>
    public NativeTile Note(string text) => text.Length == 0 ? this : Note(null, text, BottomRight, WorkBacking);

    /// <summary>Shows <paramref name="text" /> over the upper left of the preview: a state such as an empty chassis, or a unit's sale price.</summary>
    public NativeTile Tag(string text) => Note(null, text, TopLeft, TagBacking);

    /// <summary>
    ///     Shows or hides a frame in <see cref="NativeWidgets.SelectedColor" /> around the card: a plain image behind it,
    ///     larger than it.
    /// </summary>
    public NativeTile Framed(bool framed)
    {
        if (_frame == null && framed)
            _frame = Frame();
        if (_frame != null)
            _frame.SetActive(framed);
        return this;
    }

    private GameObject Frame()
    {
        var root = GameObject.transform;
        var cardRect = Card();
        var frame = (RectTransform)new GameObject("MercHavoc.ShownFrame", typeof(RectTransform), typeof(Image)).transform;
        frame.SetParent(root, false);
        frame.SetAsFirstSibling();
        frame.anchorMin = cardRect.anchorMin;
        frame.anchorMax = cardRect.anchorMax;
        frame.pivot = cardRect.pivot;
        frame.offsetMin = cardRect.offsetMin - new Vector2(FrameWidth, FrameWidth);
        frame.offsetMax = cardRect.offsetMax + new Vector2(FrameWidth, FrameWidth);
        var image = frame.GetComponent<Image>();
        image.color = NativeWidgets.SelectedColor;
        image.raycastTarget = false;
        return frame.gameObject;
    }

    /// <summary>
    ///     Fades the card and makes its button ignore presses, for an entry that can't be chosen; the card still receives
    ///     the pointer, so hovering it works.
    /// </summary>
    public NativeTile Dimmed()
    {
        Button.interactable = false;
        var group = _face.gameObject.GetComponent<CanvasGroup>();
        if (group == null)
            group = _face.gameObject.AddComponent<CanvasGroup>();
        group.alpha = DimmedAlpha;
        return this;
    }

    /// <summary>
    ///     Fades the card and shows <paramref name="text" /> across its middle in <see cref="NativeWidgets.RefusalColor" />,
    ///     for an entry that can be looked at but not chosen, such as one sold out; the card still takes presses.
    /// </summary>
    public NativeTile Stamp(string text)
    {
        var card = Card();
        var group = card.gameObject.GetComponent<CanvasGroup>();
        if (group == null)
            group = card.gameObject.AddComponent<CanvasGroup>();
        group.alpha = DimmedAlpha;

        // Over the card, outside its faded group, so the stamp keeps its full colour.
        var cover = (RectTransform)new GameObject("MercHavoc.Stamp", typeof(RectTransform)).transform;
        cover.SetParent(GameObject.transform, false);
        cover.anchorMin = card.anchorMin;
        cover.anchorMax = card.anchorMax;
        cover.pivot = card.pivot;
        cover.offsetMin = card.offsetMin;
        cover.offsetMax = card.offsetMax;
        var box = (RectTransform)new GameObject("MercHavoc.StampBox", typeof(RectTransform)).transform;
        box.SetParent(cover, false);
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
        box.anchoredPosition = new Vector2(0f, CaptionHeight / 2f);
        var backing = box.gameObject.AddComponent<Image>();
        backing.color = WorkBacking;
        backing.raycastTarget = false;
        var outline = box.gameObject.AddComponent<Outline>();
        outline.effectColor = NativeWidgets.RefusalColor;
        outline.effectDistance = new Vector2(StampBorder, StampBorder);
        var layout = box.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 2, 2);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = box.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var label = NativeWidgets.Text(_templates, box, text, StampSize, TextAlignmentOptions.Center);
        label.color = NativeWidgets.RefusalColor;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        return this;
    }

    // The card: the tile's child that holds its button; the tile's own rect is larger.
    private RectTransform Card()
    {
        var root = GameObject.transform;
        var card = Button.transform;
        while (card.parent != root && card.parent != null)
            card = card.parent;
        return (RectTransform)card;
    }

    // Shows an icon and a text in a corner of the preview.
    private NativeTile Note(Sprite? icon, string text, Vector2 corner, Color backingColor)
    {
        var row = (RectTransform)new GameObject("MercHavoc.Work", typeof(RectTransform)).transform;
        row.SetParent(_face, false);
        row.anchorMin = row.anchorMax = row.pivot = corner;
        row.anchoredPosition = new Vector2(corner.x > 0f ? -PreviewInset : PreviewInset, corner.y > 0f ? -PreviewInset : CaptionHeight + PreviewInset);
        var backing = row.gameObject.AddComponent<Image>();
        backing.color = backingColor;
        backing.raycastTarget = false;
        var group = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        group.padding = new RectOffset(3, 3, 1, 1);
        group.spacing = 3f;
        group.childAlignment = TextAnchor.MiddleRight;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = group.childForceExpandHeight = false;
        var fitter = row.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (icon != null)
        {
            var image = new GameObject("MercHavoc.WorkIcon", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(row, false);
            image.sprite = icon;
            image.color = NativeWidgets.SelectedColor;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var size = NativeWidgets.Layout(image);
            size.preferredWidth = size.preferredHeight = WorkIconSize;
        }

        var label = NativeWidgets.Text(_templates, row, text, WorkSize, TextAlignmentOptions.MidlineRight);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        return this;
    }

    /// <summary>Tints the preview in the colour the game gives an unlockable item, or clears the tint.</summary>
    public NativeTile Selected(bool selected)
    {
        if (_selection != null)
            _selection.color = new Color(_highlight.r, _highlight.g, _highlight.b, selected ? SelectedAlpha : 0f);
        return this;
    }

    internal static NativeTile Create(NativeTemplates templates, Transform parent, ItemData? item, string caption, Action onClick)
    {
        var (prepared, parts) = Prepared(templates);
        var copy = NativeClone.Stage(prepared, $"MercHavoc.Tile {caption}");
        var root = copy.transform;
        var preview = NativeClone.Follow<Image>(root, parts.Preview);
        var typeColour = NativeClone.Follow<Image>(root, parts.TypeColour);
        var typeIcon = NativeClone.Follow<TypeIconHandler>(root, parts.TypeIcon);
        var selection = NativeClone.Follow<Image>(root, parts.Selection);
        var button = NativeClone.Follow<Button>(root, parts.Button)!;
        var isWeapon = item is EquipmentItemData && parts.WeaponTypes != null && parts.WeaponTypes.ItemTypeList.Contains(item.ItemType);

        if (item != null)
        {
            if (preview != null)
            {
                preview.sprite = item.Preview32;
                preview.preserveAspect = true;
            }

            if (item.ItemType != null)
            {
                if (typeIcon != null)
                    typeIcon.ItemType = item.ItemType;
                if (typeColour != null)
                    typeColour.color = new Color(item.ItemType.TypeColor.r, item.ItemType.TypeColor.g, item.ItemType.TypeColor.b, typeColour.color.a);
            }
        }
        else if (typeColour != null)
            typeColour.color = new Color(EmptyStrip.r, EmptyStrip.g, EmptyStrip.b, typeColour.color.a);

        var size = isWeapon ? (int)((EquipmentItemData)item!).Size : -1;
        for (var i = 0; i < parts.Sizes.Length; i++)
            if (NativeClone.Follow<Transform>(root, parts.Sizes[i]) is { } icon)
                icon.gameObject.SetActive(i == size);

        button.onClick.AddListener(() => onClick());
        NativeClone.Place(copy, parent);

        var card = preview != null ? preview.transform.parent : null;
        var face = card != null ? card : button.transform;
        var captionText = NativeWidgets.Text(templates, face, caption, CaptionSize, TextAlignmentOptions.Bottom);
        captionText.overflowMode = TextOverflowModes.Ellipsis;
        captionText.textWrappingMode = TextWrappingModes.NoWrap;
        captionText.enableAutoSizing = true;
        captionText.fontSizeMin = SmallestCaption;
        captionText.fontSizeMax = CaptionSize;
        Inset(captionText.rectTransform, CaptionHeight, false);
        // The badge covers the type colour strip, right of the type icon and clear of the preview, which can be as wide as
        // the tile. It is the button's last child, so it draws on top and the caption stays the button's first text.
        var strip = typeColour != null ? ChildOf(button.transform, typeColour.transform) : null;
        var badge = NativeWidgets.Text(templates, strip != null ? button.transform : face, "", BadgeSize, TextAlignmentOptions.Right);
        badge.overflowMode = TextOverflowModes.Overflow;
        if (strip != null)
            Cover(badge.rectTransform, strip);
        else
            Inset(badge.rectTransform, CaptionHeight, true);
        var tile = new NativeTile(templates, face, copy, button, captionText, badge, preview, selection, parts.Highlight);
        return tile.Badge(null).Selected(false);
    }

    /// <summary>Makes the stripped copy of the tile prefab that tiles are copied from, which the first tile would otherwise make.</summary>
    internal static void Prepare(NativeTemplates templates) => Prepared(templates);

    private static (GameObject Prepared, Parts Parts) Prepared(NativeTemplates templates) => NativeClone.Prepare(templates.Tile, "tile", Prepare);

    // The tile prefab without game behaviour and what depends on the item: the parts are found through the references
    // of the original's UiResearchNoteHandler before it is stripped.
    private static Parts Prepare(GameObject copy)
    {
        var note = copy.GetComponent<UiResearchNoteHandler>();
        var preview = note._itemPreviewImage;
        var typeColour = note._itemTypeColourImage;
        var typeIcon = note._typeIconHandler;
        var selection = note._noteAvailableColourImage;
        var highlight = note._availableColor;
        var weaponTypes = note._weaponTypeListData;
        var sizes = new[] { note._itemSizeIconPortable, note._itemSizeIconSmall, note._itemSizeIconMedium, note._itemSizeIconLarge, note._itemSizeIconTitan };
        foreach (var indicator in new[] { note._unlockedIndicator, note._canUnlockIndicator })
            if (indicator != null)
                indicator.SetActive(false);
        if (note._hasEngineeringConnectionImage != null)
            note._hasEngineeringConnectionImage.enabled = false;
        if (note._engineeringIcon != null)
            note._engineeringIcon.gameObject.SetActive(false);

        NativeClone.Strip(copy, typeof(TypeIconHandler));

        // The card's sound-playing button takes the clicks; the item card that draws over it moves under it, so the
        // caption is the button's label. The other buttons would only duplicate it.
        var button = copy.GetComponentsInChildren<Button>(true).OrderBy(b => b.GetComponent<ButtonDataSetter>() == null).First();
        foreach (var other in copy.GetComponentsInChildren<Button>(true).Where(b => b != button))
            Object.DestroyImmediate(other);
        var card = preview != null ? preview.transform.parent : null;
        if (card != null && !card.IsChildOf(button.transform))
            card.SetParent(button.transform, true);
        foreach (var text in (card != null ? card : copy.transform).GetComponentsInChildren<TMP_Text>(true))
            text.gameObject.SetActive(false);

        // The button's colour tint shows on an opaque image of the card while it is hovered or pressed; it goes behind the
        // preview, which stays visible over it.
        if (preview != null && button.targetGraphic is { } tinted && tinted.transform.parent == preview.transform.parent &&
            tinted.transform.GetSiblingIndex() > preview.transform.GetSiblingIndex())
            tinted.transform.SetSiblingIndex(preview.transform.GetSiblingIndex());

        // The preview keeps the card above the caption's strip.
        if (preview != null)
        {
            var rect = preview.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(PreviewInset, CaptionHeight + PreviewInset);
            rect.offsetMax = new Vector2(-PreviewInset, -PreviewInset);
        }

        button.interactable = true;
        var root = copy.transform;
        DropInactive(root, new Component?[] { button, preview, typeColour, typeIcon, selection }.Concat(sizes.Select(s => s == null ? null : s.transform)));
        return new Parts(NativeClone.PathTo(root, button)!, NativeClone.PathTo(root, preview), NativeClone.PathTo(root, typeColour),
            NativeClone.PathTo(root, typeIcon), NativeClone.PathTo(root, selection), sizes.Select(s => NativeClone.PathTo(root, s == null ? null : s.transform)).ToArray(),
            highlight, weaponTypes);
    }

    // Where the tile's parts are in a copy of the prepared prefab, as child indices from its root.
    private sealed class Parts(int[] button, int[]? preview, int[]? typeColour, int[]? typeIcon, int[]? selection, int[]?[] sizes, Color highlight, ItemTypeListData? weaponTypes)
    {
        public int[] Button { get; } = button;
        public int[]? Preview { get; } = preview;
        public int[]? TypeColour { get; } = typeColour;
        public int[]? TypeIcon { get; } = typeIcon;
        public int[]? Selection { get; } = selection;
        public int[]?[] Sizes { get; } = sizes;
        public Color Highlight { get; } = highlight;
        public ItemTypeListData? WeaponTypes { get; } = weaponTypes;
    }

    // Destroys the inactive objects under root that aren't kept parts or hold one: the game's tooltips, indicators and
    // texts the tile never shows, which would only make each copy slower to make.
    private static void DropInactive(Transform root, IEnumerable<Component?> kept)
    {
        var keep = new HashSet<Transform>();
        foreach (var part in kept)
            for (var t = part == null ? null : part.transform; t != null && keep.Add(t); t = t.parent)
            {
            }

        var unused = root.GetComponentsInChildren<Transform>(true).Where(t => t != root && !t.gameObject.activeSelf && !keep.Contains(t)).ToList();
        foreach (var t in unused)
            if (t != null)
                Object.DestroyImmediate(t.gameObject);
    }

    // The child of root that holds descendant, or null.
    private static RectTransform? ChildOf(Transform root, Transform descendant)
    {
        for (var t = descendant; t != null; t = t.parent)
            if (t.parent == root)
                return t as RectTransform;
        return null;
    }

    // Places a text over its sibling, inset by a few units at the sides.
    private static void Cover(RectTransform rect, RectTransform sibling)
    {
        rect.anchorMin = sibling.anchorMin;
        rect.anchorMax = sibling.anchorMax;
        rect.pivot = sibling.pivot;
        rect.offsetMin = sibling.offsetMin + new Vector2(4f, 0f);
        rect.offsetMax = sibling.offsetMax - new Vector2(4f, 0f);
    }

    // Places a text in a strip of the given height along its parent's top or bottom edge, inset by a few units.
    private static void Inset(RectTransform rect, float height, bool top)
    {
        var edge = top ? 1f : 0f;
        rect.anchorMin = new Vector2(0f, edge);
        rect.anchorMax = new Vector2(1f, edge);
        rect.pivot = new Vector2(0.5f, edge);
        rect.anchoredPosition = new Vector2(0f, top ? -2f : 2f);
        rect.sizeDelta = new Vector2(-8f, height);
    }
}
