using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Items;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Keywords;

/// <summary>
///     A keyword's tooltip in the look of the game's own (<see cref="TypeIconHandler" />'s, copied from the stat card
///     template): its title in the accent colour and its text in one text, then its number rows, each a name and a value. One
///     floating tooltip follows the hovered keyword (<see cref="ShowOver" />); <see cref="KeywordStack" /> shows several
///     at once.
/// </summary>
[Feature(CardKeywordRows.FeatureName)]
[RequiresMember(typeof(TypeIconHandler), nameof(TypeIconHandler._tooltipObject))]
[RequiresMember(typeof(TypeIconHandler), nameof(TypeIconHandler._tooltipText))]
internal sealed class KeywordTooltip : MonoBehaviour
{
    private const float MaxTextWidth = 480f;
    private const float Gap = 4f;
    private const int SortingAbove = 100;

    private static KeywordTooltip? _floating;
    private static Transform? _floatingTarget;

    private TMP_Text _text = null!;
    private GameObject _rowTemplate = null!;

    private RectTransform Rect => (RectTransform)transform;

    /// <summary>A tooltip with <paramref name="keyword" /> under <paramref name="parent" />, or null without the stat card template.</summary>
    public static KeywordTooltip? Create(Transform parent, KeywordText keyword)
    {
        if (Template() is not { } template)
            return null;
        var (prepared, paths) = template;
        var copy = NativeClone.Stage(prepared, "MercHavoc.KeywordTooltip");
        var tooltip = copy.AddComponent<KeywordTooltip>();
        tooltip._text = NativeClone.Follow<TMP_Text>(copy.transform, paths.Text)!;
        tooltip._rowTemplate = NativeClone.Follow<Transform>(copy.transform, paths.Row)!.gameObject;
        var canvas = copy.GetComponent<Canvas>();
        if (canvas != null)
            canvas.overrideSorting = false;
        // The game's tooltip ignores the groups above it; a stacked one fades with its card.
        foreach (var group in copy.GetComponents<CanvasGroup>())
            group.ignoreParentGroups = false;
        NativeClone.Place(copy, parent);
        tooltip.Fill(keyword);
        return tooltip;
    }

    /// <summary>
    ///     Shows the floating tooltip with <paramref name="keyword" /> above <paramref name="target" />, or below it where there
    ///     is no room above; with <paramref name="below" />, the other way round.
    /// </summary>
    public static void ShowOver(RectTransform target, KeywordText keyword, bool below = false)
    {
        var canvas = target.GetComponentInParent<Canvas>();
        if (canvas == null)
            return;
        var root = canvas.rootCanvas;
        if (_floating == null)
        {
            _floating = Create(root.transform, keyword);
            if (_floating == null)
                return;
        }

        var tooltip = _floating;
        tooltip.transform.SetParent(root.transform, false);
        tooltip.transform.SetAsLastSibling();
        var own = tooltip.GetComponent<Canvas>();
        if (own != null)
        {
            own.overrideSorting = true;
            own.sortingLayerID = root.sortingLayerID;
            own.sortingOrder = root.sortingOrder + SortingAbove;
        }

        tooltip.gameObject.SetActive(true);
        tooltip.Fill(keyword);
        tooltip.Place(target, (RectTransform)root.transform, below);
        _floatingTarget = target;
    }

    /// <summary>Hides the floating tooltip if it shows for <paramref name="target" />.</summary>
    public static void HideFor(Transform target)
    {
        if (_floating != null && _floatingTarget == target)
            _floating.gameObject.SetActive(false);
        if (_floatingTarget == target)
            _floatingTarget = null;
    }

    /// <summary>Fills the tooltip with <paramref name="keyword" />'s texts.</summary>
    public void Fill(KeywordText keyword)
    {
        var accent = ColorUtility.ToHtmlStringRGB(NativeWidgets.SelectedColor);
        _text.text = $"<color=#{accent}>{keyword.Title}</color>\n{keyword.Tooltip}";
        _text.textWrappingMode = TextWrappingModes.Normal;
        var unwrapped = _text.GetPreferredValues(_text.text, float.PositiveInfinity, float.PositiveInfinity).x;
        NativeWidgets.Layout(_text).preferredWidth = Mathf.Min(unwrapped, MaxTextWidth);

        for (var i = transform.childCount - 1; i >= 0; i--)
            if (transform.GetChild(i).name == "MercHavoc.KeywordRow")
                DestroyImmediate(transform.GetChild(i).gameObject);
        var nameWidth = 0f;
        var names = keyword.Rows.Select(row =>
        {
            var copy = Instantiate(_rowTemplate, transform, false);
            copy.name = "MercHavoc.KeywordRow";
            copy.SetActive(true);
            var texts = copy.GetComponentsInChildren<TMP_Text>(true);
            texts[0].text = row.Name;
            texts[0].color = NativeWidgets.MutedColor;
            texts[1].text = row.Value;
            texts[1].alignment = TextAlignmentOptions.MidlineLeft;
            texts[1].gameObject.SetActive(true);
            // The value takes the row's width past the names, so the values line up.
            var group = copy.GetComponent<HorizontalLayoutGroup>();
            if (group != null)
                group.childForceExpandWidth = false;
            NativeWidgets.Layout(texts[1]).flexibleWidth = 1f;
            // The game's row has a separator text after the value and an icon; the keyword's rows have neither.
            foreach (var extra in texts.Skip(2))
                extra.gameObject.SetActive(false);
            foreach (var icon in copy.GetComponentsInChildren<Image>(true).Where(image => image.name == "DotIcon"))
                icon.gameObject.SetActive(false);
            nameWidth = Mathf.Max(nameWidth, texts[0].GetPreferredValues(row.Name).x);
            return texts[0];
        }).ToList();
        foreach (var name in names)
            NativeWidgets.Layout(name).minWidth = nameWidth;

        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(Rect);
    }

    // Above the target's left edge (below it with preferBelow), inside the root canvas: on the other side where this one would leave it.
    private void Place(RectTransform target, RectTransform root, bool preferBelow)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Vector2 bottomLeft = root.InverseTransformPoint(corners[0]), topLeft = root.InverseTransformPoint(corners[1]);
        var size = Rect.rect.size;
        var bounds = root.rect;
        var fitsAbove = topLeft.y + Gap + size.y <= bounds.yMax;
        var fitsBelow = bottomLeft.y - Gap - size.y >= bounds.yMin;
        var above = preferBelow ? !fitsBelow && fitsAbove : fitsAbove;
        Rect.pivot = above ? Vector2.zero : Vector2.up;
        var x = Mathf.Clamp(topLeft.x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
        Rect.localPosition = new Vector3(x, above ? topLeft.y + Gap : bottomLeft.y - Gap, 0f);
    }

    // The game's tooltip, stripped, with the paths to its text and its row template; null without the stat card template.
    private static (GameObject Prepared, (int[] Text, int[] Row) Paths)? Template()
    {
        var card = NativeTemplates.Current?.ItemInformation;
        var icon = card == null ? null : card.GetComponentsInChildren<TypeIconHandler>(true).FirstOrDefault(i => i._tooltipObject != null && i._tooltipText != null);
        if (icon == null)
            return null;
        return NativeClone.Prepare(icon._tooltipObject, "keyword tooltip", copy =>
        {
            var source = icon._tooltipObject.transform;
            (int[] Text, int[] Row) parts = (
                NativeClone.PathTo(source, icon._tooltipText)!,
                NativeClone.PathTo(source, source.GetComponentInChildren<ToolTipListItemHandler>(true))!);
            NativeClone.Strip(copy);
            copy.SetActive(true);
            NativeClone.Follow<Transform>(copy.transform, parts.Row)!.gameObject.SetActive(false);
            return parts;
        });
    }
}
