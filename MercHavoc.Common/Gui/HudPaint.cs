using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Common.Gui;

/// <summary>
///     IMGUI drawing for the mod's mission HUD, which sits without a panel over the game world: text with a dark
///     outline, plain fills and frames, and a tab hanging from the top edge with sloped sides. Call from <c>OnGUI</c>;
///     coordinates are in the current <c>GUI.matrix</c>'s space.
/// </summary>
public static class HudPaint
{
    /// <summary>The outline around HUD text and pictures, so they stay readable over bright ground.</summary>
    public static readonly Color Outline = new(0f, 0f, 0f, 0.85f);

    private static readonly Vector2[] OutlineOffsets =
    [
        new(-1, -1), new(0, -1), new(1, -1), new(-1, 0), new(1, 0), new(-1, 1), new(0, 1), new(1, 1)
    ];

    private static readonly Dictionary<(int, int, Color, Color, int), Texture2D> Slopes = new();
    private static int _slopesScreenHeight;

    /// <summary><paramref name="text" /> in <paramref name="color" /> with an outline <paramref name="outline" /> wide, laid out by <paramref name="style" />.</summary>
    public static void Text(Rect rect, string text, GUIStyle style, Color color, float outline = 1.5f)
    {
        TextOutline(rect, text, style, outline);
        Label(rect, text, style, color);
    }

    /// <summary>The outline <see cref="Text" /> draws around <paramref name="text" />, without the text.</summary>
    public static void TextOutline(Rect rect, string text, GUIStyle style, float outline = 1.5f)
    {
        var previous = style.normal.textColor;
        style.normal.textColor = Outline;
        foreach (var offset in OutlineOffsets)
            GUI.Label(new Rect(rect.position + offset * outline, rect.size), text, style);
        style.normal.textColor = previous;
    }

    /// <summary><paramref name="text" /> in <paramref name="color" /> without an outline, laid out by <paramref name="style" />.</summary>
    public static void Label(Rect rect, string text, GUIStyle style, Color color)
    {
        var previous = style.normal.textColor;
        style.normal.textColor = color;
        GUI.Label(rect, text, style);
        style.normal.textColor = previous;
    }

    /// <summary>Fills <paramref name="rect" /> with <paramref name="color" />.</summary>
    public static void Fill(Rect rect, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    /// <summary>A frame <paramref name="thickness" /> wide just inside <paramref name="rect" />.</summary>
    public static void Frame(Rect rect, Color color, float thickness)
    {
        Fill(new Rect(rect.x, rect.y, rect.width, thickness), color);
        Fill(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
        Fill(new Rect(rect.x, rect.y + thickness, thickness, rect.height - 2 * thickness), color);
        Fill(new Rect(rect.xMax - thickness, rect.y + thickness, thickness, rect.height - 2 * thickness), color);
    }

    /// <summary>
    ///     A tab hanging from the top of <paramref name="rect" />: as wide as the rect at its top, narrowing by
    ///     <paramref name="slant" /> on each side down to its bottom, filled with <paramref name="fill" /> and edged with
    ///     <paramref name="edge" /> along its sloped sides and bottom.
    /// </summary>
    public static void Tab(Rect rect, float slant, Color fill, Color edge, float edgeWidth)
    {
        var middle = new Rect(rect.x + slant, rect.y, rect.width - 2 * slant, rect.height);
        Fill(new Rect(middle.x, middle.y, middle.width, middle.height - edgeWidth), fill);
        Fill(new Rect(middle.x, middle.yMax - edgeWidth, middle.width, edgeWidth), edge);

        // The side is drawn at the screen's resolution so its stepped slope stays sharp.
        var scale = GUI.matrix.lossyScale.y;
        var slope = Slope(Mathf.CeilToInt(slant * scale), Mathf.CeilToInt(rect.height * scale), fill, edge, Mathf.Max(1, Mathf.RoundToInt(edgeWidth * scale)));
        GUI.DrawTextureWithTexCoords(new Rect(rect.x, rect.y, slant, rect.height), slope, new Rect(0, 0, 1, 1));
        GUI.DrawTextureWithTexCoords(new Rect(middle.xMax, rect.y, slant, rect.height), slope, new Rect(1, 0, -1, 1));
    }

    // The left side of a tab: a triangle whose slope runs from the top left to the bottom right, edged along the slope and the bottom.
    // Sides made for another screen height are dropped, so resizing the window doesn't pile them up.
    private static Texture2D Slope(int width, int height, Color fill, Color edge, int edgeWidth)
    {
        if (_slopesScreenHeight != Screen.height)
        {
            foreach (var slope in Slopes.Values)
                if (slope != null)
                    Object.Destroy(slope);
            Slopes.Clear();
            _slopesScreenHeight = Screen.height;
        }

        var key = (width, height, fill, edge, edgeWidth);
        if (Slopes.TryGetValue(key, out var cached) && cached != null)
            return cached;

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[width * height];
        for (var row = 0; row < height; row++)
        {
            var fromTop = height - 1 - row;
            var boundary = (fromTop + 0.5f) * width / height;
            for (var x = 0; x < width; x++)
            {
                var inside = x + 0.5f >= boundary;
                var onEdge = inside && (x + 0.5f - boundary < edgeWidth * 1.4f || fromTop >= height - edgeWidth);
                pixels[row * width + x] = !inside ? Color.clear : onEdge ? edge : fill;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        Slopes[key] = texture;
        return texture;
    }
}
