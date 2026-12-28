using MercHavoc.Core.Worlds;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     The name of a sector on the strategic map with its holder's emblem; under a contested one's, with both sides' emblems,
///     the front in segments of their colours. The pointer goes through it.
/// </summary>
internal sealed class SectorLabel
{
    private const float Height = 33f;
    private const float ChipSide = 30f;
    private const float TextGap = 11f;
    private const float Border = 1.5f;
    private const float BarHeight = 7.5f;
    private const float BarMargin = 6f;

    // How far a label stays from the map's left edge.
    private const float EdgeMargin = 12f;

    private static readonly Color Fill = new(0.067f, 0.059f, 0.055f);
    private static readonly Color FrameColour = new(0.59f, 0.58f, 0.565f);

    private readonly LocationNote _template;
    private readonly Transform _parent;
    private readonly Sector _sector;
    private MapBox? _box;
    private (SectorState State, float Scale)? _shown;

    /// <summary>A label of <paramref name="sector" /> on <paramref name="parent" />, whose bottom-left corner is the map's, made of copies of <paramref name="template" />.</summary>
    public SectorLabel(LocationNote template, Transform parent, Sector sector)
    {
        _template = template;
        _parent = parent;
        _sector = sector;
    }

    /// <summary>The label's box, once it was shown.</summary>
    public RectTransform Rect => _box!.Rect;

    /// <summary>Shows <paramref name="state" />. A label that hasn't changed isn't built anew.</summary>
    public void Show(SectorState state)
    {
        var scale = _parent.GetComponentInParent<Canvas>(true).rootCanvas.scaleFactor;
        if (_shown == (state, scale))
            return;

        _shown = (state, scale);
        if (_box != null)
        {
            _box.Rect.gameObject.SetActive(false);
            Object.Destroy(_box.Rect.gameObject);
        }

        _box = MapBox.Create(_template, _parent, $"MercHavoc.Sector {_sector.Id}", _sector.Name, Fill, Color.white);
        if (_box.Frame != null)
            _box.Frame.color = FrameColour;

        Holder[] sides = state.Contest == null ? [state.Holder] : [state.Holder, state.Contest.By];
        var textWidth = Mathf.Ceil(_box.Text.preferredWidth);
        var textLeft = Border + sides.Length * ChipSide + TextGap;
        var size = new Vector2(textLeft + textWidth + TextGap, state.Contest == null ? Height : Height + 2f * BarHeight);
        // The label's place is the centre of the name's line; the front hangs below it.
        var centre = new Vector2(Mathf.Max((float)_sector.Label.X, EdgeMargin + size.x / 2f), (float)_sector.Label.Y + (Height - size.y) / 2f);
        _box.Place(Vector2.zero, centre, size);
        HolderLook.Place(_box.Text.rectTransform, new Vector2(textLeft, 0f), new Vector2(textWidth, Height));
        for (var i = 0; i < sides.Length; i++)
            HolderLook.Chip(_box.Content, sides[i], new Vector2(Border + i * ChipSide, Border), ChipSide);
        if (state.Contest is { } contest)
            HolderLook.Front(_box.Content, state.Holder, contest, new Vector2(BarMargin, Height + 2f), new Vector2(size.x - 2f * BarMargin, BarHeight));
        _box.LetPointerThrough();
    }
}
