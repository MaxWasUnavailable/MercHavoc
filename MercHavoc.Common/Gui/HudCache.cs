using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Common.Gui;

/// <summary>
///     The text outlines and frames of a docked HUD part, painted into a texture when they change and drawn from it
///     otherwise, with the texts drawn over them: the part looks as it does drawn with <see cref="HudPaint.Text" /> and
///     <see cref="HudPaint.Frame" />, for two draw calls a text instead of nine. Record the part's texts and frames on the
///     repaint pass, then call <see cref="Draw" /> after what lies under them. The texture gives back black and opaque
///     frames as they were drawn; a frame of a translucent colour other than black would come back darker.
/// </summary>
public sealed class HudCache
{
    private const int Margin = 2;

    private readonly List<Mark> _marks = [];
    private readonly List<Mark> _painted = [];
    private readonly List<Label> _labels = [];
    private Matrix4x4 _paintedMatrix;
    private RenderTexture? _texture;
    private RectInt _area;

    /// <summary>
    ///     <paramref name="text" /> in <paramref name="color" /> as <see cref="HudPaint.Text" /> draws it, with an
    ///     outline <paramref name="outline" /> wide (none for 0).
    /// </summary>
    public void Text(Rect rect, string text, GUIStyle style, Color color, float outline = 1.5f)
    {
        if (outline > 0)
            _marks.Add(new Mark(rect, text, style, HudPaint.Outline, outline));
        _labels.Add(new Label(rect, text, style, color));
    }

    /// <summary>A frame as <see cref="HudPaint.Frame" /> draws it, in black or an opaque colour.</summary>
    public void Frame(Rect rect, Color color, float thickness) => _marks.Add(new Mark(rect, null, null, color, thickness));

    /// <summary>Draws what was recorded since the last call: the outlines and frames, then the texts.</summary>
    public void Draw()
    {
        try
        {
            var matrix = GUI.matrix;
            if (_texture == null || !_texture.IsCreated() || matrix != _paintedMatrix || !Painted())
                Paint(matrix);
            if (_texture != null && _area.width > 0)
            {
                GUI.matrix = Matrix4x4.identity;
                GUI.DrawTexture(new Rect(_area.x, _area.y, _area.width, _area.height), _texture);
                GUI.matrix = matrix;
            }

            foreach (var label in _labels)
                HudPaint.Label(label.Rect, label.Text, label.Style, label.Color);
        }
        finally
        {
            _marks.Clear();
            _labels.Clear();
        }
    }

    private bool Painted()
    {
        if (_marks.Count != _painted.Count)
            return false;
        for (var i = 0; i < _marks.Count; i++)
            if (!_marks[i].Equals(_painted[i]))
                return false;
        return true;
    }

    private void Paint(Matrix4x4 matrix)
    {
        _painted.Clear();
        _paintedMatrix = matrix;
        _area = Area(matrix);
        if (_area.width <= 0 || _area.height <= 0)
            return;

        if (_texture == null || _texture.width != _area.width || _texture.height != _area.height)
        {
            if (_texture != null)
                Object.Destroy(_texture);
            _texture = new RenderTexture(_area.width, _area.height, 0, RenderTextureFormat.ARGB32)
            {
                hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
        }

        var previous = RenderTexture.active;
        GL.PushMatrix();
        try
        {
            RenderTexture.active = _texture;
            GL.Clear(false, true, Color.clear);
            // Setting GUI.matrix maps the active render target's pixels from its top left.
            GUI.matrix = Matrix4x4.Translate(new Vector3(-_area.x, -_area.y, 0)) * matrix;
            foreach (var mark in _marks)
                if (mark.Text == null)
                    HudPaint.Frame(mark.Rect, mark.Color, mark.Width);
                else
                    HudPaint.TextOutline(mark.Rect, mark.Text, mark.Style!, mark.Width);
        }
        finally
        {
            GL.PopMatrix();
            RenderTexture.active = previous;
            GUI.matrix = matrix;
        }

        _painted.AddRange(_marks);
    }

    // The screen pixels the marks cover: a text's outline reaches past its rect where the text overflows it.
    private RectInt Area(Matrix4x4 matrix)
    {
        if (_marks.Count == 0)
            return default;

        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        foreach (var mark in _marks)
        {
            var rect = mark.Rect;
            if (mark.Text != null)
            {
                var size = mark.Style!.CalcSize(new GUIContent(mark.Text));
                var overflowX = Mathf.Max(0, size.x - rect.width) + mark.Width;
                var overflowY = Mathf.Max(0, size.y - rect.height) + mark.Width;
                rect = new Rect(rect.x - overflowX, rect.y - overflowY, rect.width + 2 * overflowX, rect.height + 2 * overflowY);
            }

            var min = matrix.MultiplyPoint3x4(rect.min);
            var max = matrix.MultiplyPoint3x4(rect.max);
            xMin = Mathf.Min(xMin, min.x);
            yMin = Mathf.Min(yMin, min.y);
            xMax = Mathf.Max(xMax, max.x);
            yMax = Mathf.Max(yMax, max.y);
        }

        var x = Mathf.Max(0, Mathf.FloorToInt(xMin) - Margin);
        var y = Mathf.Max(0, Mathf.FloorToInt(yMin) - Margin);
        var right = Mathf.Min(Screen.width, Mathf.CeilToInt(xMax) + Margin);
        var bottom = Mathf.Min(Screen.height, Mathf.CeilToInt(yMax) + Margin);
        return new RectInt(x, y, right - x, bottom - y);
    }

    // A text's outline (with its text and style) or a frame (without), as recorded.
    private readonly record struct Mark(Rect Rect, string? Text, GUIStyle? Style, Color Color, float Width);

    private readonly record struct Label(Rect Rect, string Text, GUIStyle Style, Color Color);
}
