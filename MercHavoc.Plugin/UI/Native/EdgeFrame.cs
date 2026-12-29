using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>A frame along the inside of a box's edges, over what the box holds and outside its layout; it lets the pointer through.</summary>
internal sealed class EdgeFrame
{
    // Left, right, bottom and top.
    private static readonly (Vector2 Min, Vector2 Max)[] Edges =
        [(Vector2.zero, Vector2.up), (Vector2.right, Vector2.one), (Vector2.zero, Vector2.right), (Vector2.up, Vector2.one)];

    private readonly Image[] _edges;

    /// <summary>Adds a frame of <paramref name="color" />, <paramref name="width" /> units wide, to <paramref name="box" />.</summary>
    public EdgeFrame(Transform box, Color color, float width)
    {
        _edges = Edges.Select(edge =>
        {
            var rect = NativeWidgets.Fill(box, "MercHavoc.Edge", color);
            NativeWidgets.Layout(rect).ignoreLayout = true;
            rect.anchorMin = edge.Min;
            rect.anchorMax = edge.Max;
            rect.pivot = (edge.Min + edge.Max) / 2f;
            return rect.GetComponent<Image>();
        }).ToArray();
        Show(color, width);
    }

    /// <summary>Changes the frame's colour and width.</summary>
    public void Show(Color color, float width)
    {
        for (var i = 0; i < _edges.Length; i++)
        {
            _edges[i].color = color;
            // An edge along the box's height is as wide as the frame, one along its width as tall.
            _edges[i].rectTransform.sizeDelta = Edges[i].Min.x == Edges[i].Max.x ? new Vector2(width, 0f) : new Vector2(0f, width);
        }
    }
}
