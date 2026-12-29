using System.Collections.Generic;
using MercHavoc.Core.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native.Contracts;

/// <summary>A way over the strategic map: amber dashes on a dark band. Its points are in units from the bottom-left corner of its rect; the pointer goes through it.</summary>
internal sealed class WayLine : MaskableGraphic
{
    private const float BandWidth = 9.75f;
    private const float DashWidth = 3.75f;
    private const float DashLength = 9f;
    private const float GapLength = 6f;

    private static readonly Color Band = new(0.05f, 0.05f, 0.05f, 0.6f);

    private IReadOnlyList<MapPoint> _points = [];

    private Color _dash;

    /// <summary>Adds a line with dashes of <paramref name="dash" /> that covers <paramref name="parent" /> and shows no way yet.</summary>
    public static WayLine Create(Transform parent, Color dash)
    {
        var line = new GameObject("MercHavoc.Way", typeof(RectTransform), typeof(CanvasRenderer)).AddComponent<WayLine>();
        line._dash = dash;
        line.transform.SetParent(parent, false);
        line.rectTransform.anchorMin = Vector2.zero;
        line.rectTransform.anchorMax = Vector2.one;
        line.rectTransform.offsetMin = line.rectTransform.offsetMax = Vector2.zero;
        line.raycastTarget = false;
        return line;
    }

    /// <summary>Shows the way over <paramref name="points" />; none hides it.</summary>
    public void Show(IReadOnlyList<MapPoint> points)
    {
        _points = points;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        for (var i = 1; i < _points.Count; i++)
            Quad(vh, Point(i - 1), Point(i), BandWidth, Band);

        // The dashes run on around the corners.
        var travelled = 0f;
        for (var i = 1; i < _points.Count; i++)
        {
            Vector2 from = Point(i - 1), to = Point(i);
            var length = Vector2.Distance(from, to);
            for (var start = -(travelled % (DashLength + GapLength)); start < length; start += DashLength + GapLength)
            {
                float a = Mathf.Max(start, 0f), b = Mathf.Min(start + DashLength, length);
                if (b > a)
                    Quad(vh, Vector2.Lerp(from, to, a / length), Vector2.Lerp(from, to, b / length), DashWidth, _dash);
            }

            travelled += length;
        }
    }

    private Vector2 Point(int index) => rectTransform.rect.min + new Vector2((float)_points[index].X, (float)_points[index].Y);

    private static void Quad(VertexHelper vh, Vector2 from, Vector2 to, float width, Color colour)
    {
        var side = Vector2.Perpendicular((to - from).normalized) * (width / 2f);
        var first = vh.currentVertCount;
        foreach (var corner in new[] { from - side, from + side, to + side, to - side })
            vh.AddVert(corner, colour, Vector4.zero);
        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first, first + 2, first + 3);
    }
}
