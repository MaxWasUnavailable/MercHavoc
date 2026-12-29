using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Worlds;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>
///     Areas of the strategic map filled with one colour, or with slanted stripes of two with a dark gap between them. Corners
///     are in units from the bottom-left corner of its rect. The pointer goes through it.
/// </summary>
internal sealed class AreaFill : MaskableGraphic
{
    // In map units: the width of a stripe and of the gap after it.
    private const int StripeWidth = 11;
    private const int GapWidth = 3;
    private const int TexelsPerUnit = 4;

    private static readonly Color Gap = new(0.03f, 0.03f, 0.03f, 0.9f);
    private static readonly Dictionary<(Color, Color), Texture2D> Stripes = new();

    private IReadOnlyList<OutlinedArea> _areas = [];
    private Texture2D? _stripes;
    private float _stripeScale;

    public override Texture mainTexture => _stripes != null ? _stripes : base.mainTexture;

    /// <summary>
    ///     Adds a fill of <paramref name="areas" /> that covers <paramref name="parent" />, with stripes <paramref name="stripeScale" />
    ///     times as wide as the map's; it shows nothing until it has a colour.
    /// </summary>
    public static AreaFill Create(Transform parent, string name, IReadOnlyList<OutlinedArea> areas, float stripeScale = 1f)
    {
        var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        var rect = (RectTransform)gameObject.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var fill = gameObject.AddComponent<AreaFill>();
        fill.raycastTarget = false;
        fill._areas = areas;
        fill._stripeScale = stripeScale;
        fill.color = Color.clear;
        return fill;
    }

    /// <summary>Fills the areas with <paramref name="colour" />, or with stripes of it and <paramref name="other" />.</summary>
    public void Show(Color colour, Color? other = null)
    {
        color = other == null ? colour : Color.white;
        _stripes = other is { } second ? StripesOf(colour, second) : null;
        SetAllDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var origin = rectTransform.rect.min;
        foreach (var area in _areas)
        {
            var first = vh.currentVertCount;
            foreach (var corner in area.Corners)
            {
                var point = new Vector2((float)corner.X, (float)corner.Y);
                // Across the stripes, which rise to the right, and once through the texture for both.
                var across = (point.x - point.y) / Mathf.Sqrt(2f) / (2 * (StripeWidth + GapWidth) * _stripeScale);
                vh.AddVert(origin + point, color, new Vector4(across, 0f));
            }

            var triangles = area.Triangles();
            for (var i = 0; i < triangles.Count; i += 3)
                vh.AddTriangle(first + triangles[i], first + triangles[i + 1], first + triangles[i + 2]);
        }
    }

    // A stripe of each colour with its gap, one texel high; made once for each pair.
    private static Texture2D StripesOf(Color a, Color b)
    {
        if (Stripes.TryGetValue((a, b), out var made) && made != null)
            return made;

        var texels = new[] { (a, StripeWidth), (Gap, GapWidth), (b, StripeWidth), (Gap, GapWidth) }
            .SelectMany(band => Enumerable.Repeat(band.Item1, band.Item2 * TexelsPerUnit)).ToArray();
        var texture = new Texture2D(texels.Length, 1, TextureFormat.RGBA32, false)
        {
            name = "MercHavoc.Stripes", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels(texels);
        texture.Apply(false, true);
        return Stripes[(a, b)] = texture;
    }
}
