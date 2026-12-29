using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MercHavoc.Common.Gui;

/// <summary>
///     Lines and ring slices for the mod's mission HUD, drawn as one batch per <see cref="Begin" />. Call from <c>OnGUI</c> on
///     the repaint pass, with no other GUI call until the batch is disposed; coordinates are in the current
///     <c>GUI.matrix</c>'s space, which only scales. Angles are in degrees clockwise from the top.
/// </summary>
public static class HudShapes
{
    private const float DegreesPerStep = 4f;

    private static Material? _material;

    /// <summary>
    ///     Starts a batch, which is drawn once it is disposed. What of its shapes would be on <paramref name="except" /> is
    ///     left out, to the grain of the pieces they are drawn in.
    /// </summary>
    public static Batch Begin(Rect? except = null)
    {
        if (_material == null)
        {
            _material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _material.SetInt("_Cull", (int)CullMode.Off);
            _material.SetInt("_ZWrite", 0);
            _material.SetInt("_ZTest", (int)CompareFunction.Always);
        }

        _material.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
        GL.Begin(GL.QUADS);
        return new Batch(GUI.matrix.lossyScale.y, QualitySettings.activeColorSpace == ColorSpace.Linear, except);
    }

    /// <summary>The point at <paramref name="degrees" /> on a circle of <paramref name="radius" /> round <paramref name="centre" />.</summary>
    public static Vector2 OnCircle(Vector2 centre, float radius, float degrees)
    {
        var angle = degrees * Mathf.Deg2Rad;
        return centre + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * radius;
    }

    /// <summary>Shapes drawn together.</summary>
    public readonly struct Batch(float scale, bool linear, Rect? except) : IDisposable
    {
        /// <summary>A line from <paramref name="from" /> to <paramref name="to" />, <paramref name="width" /> wide.</summary>
        public void Line(Vector2 from, Vector2 to, float width, Color color)
        {
            var way = (to - from).normalized;
            var side = new Vector2(-way.y, way.x) * (width / 2);
            Paint(color);
            Quad(from - side, from + side, to + side, to - side);
        }

        /// <summary>A line of dashes, each <paramref name="dash" /> long and <paramref name="gap" /> apart, counted from <paramref name="to" />.</summary>
        public void Dashes(Vector2 from, Vector2 to, float dash, float gap, float width, Color color)
        {
            var length = (to - from).magnitude;
            var way = (from - to) / Mathf.Max(length, 0.01f);
            for (var at = 0f; at < length; at += dash + gap)
                Line(to + way * at, to + way * Mathf.Min(at + dash, length), width, color);
        }

        /// <summary>The corners of a <paramref name="half" /> times two wide square round <paramref name="centre" />, each arm <paramref name="arm" /> long.</summary>
        public void Brackets(Vector2 centre, float half, float arm, float width, Color color)
        {
            for (var x = -1; x <= 1; x += 2)
            for (var y = -1; y <= 1; y += 2)
            {
                var corner = centre + new Vector2(x, y) * half;
                Line(corner + new Vector2(x * width / 2, 0), corner - new Vector2(x * arm, 0), width, color);
                Line(corner, corner - new Vector2(0, y * arm), width, color);
            }
        }

        /// <summary>A filled circle of <paramref name="radius" /> round <paramref name="centre" />.</summary>
        public void Disc(Vector2 centre, float radius, Color color)
        {
            const int steps = 16;
            Paint(color);
            for (var i = 0; i < steps; i += 2)
                Quad(centre, OnCircle(centre, radius, i * 360f / steps), OnCircle(centre, radius, (i + 1) * 360f / steps), OnCircle(centre, radius, (i + 2) * 360f / steps));
        }

        /// <summary>A square standing on its corner round <paramref name="centre" />, <paramref name="radius" /> from it to each corner.</summary>
        public void Diamond(Vector2 centre, float radius, float width, Color color)
        {
            var previous = centre + Vector2.left * radius;
            foreach (var way in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
            {
                var corner = centre + way * radius;
                Line(previous, corner, width, color);
                previous = corner;
            }
        }

        /// <summary>An arrow from <paramref name="from" /> to <paramref name="to" />, its head <paramref name="head" /> long.</summary>
        public void Arrow(Vector2 from, Vector2 to, float head, float width, Color color)
        {
            var way = (to - from).normalized;
            var side = new Vector2(-way.y, way.x) * (head / 2);
            var neck = to - way * head;
            Line(from, neck, width, color);
            Quad(neck - side, neck + side, to, to);
        }

        /// <summary>The slice of a ring filled with <paramref name="fill" /> and edged with <paramref name="edge" />.</summary>
        public void Slice(in RingSlice slice, Color fill, Color edge, float width)
        {
            var steps = Mathf.Max(1, Mathf.CeilToInt(slice.Sweep / DegreesPerStep));
            Paint(fill);
            for (var i = 0; i < steps; i++)
            {
                float from = (float)i / steps, to = (float)(i + 1) / steps;
                Quad(slice.At(false, from), slice.At(true, from), slice.At(true, to), slice.At(false, to));
            }

            for (var i = 0; i < steps; i++)
            {
                float from = (float)i / steps, to = (float)(i + 1) / steps;
                Line(slice.At(false, from), slice.At(false, to), width, edge);
                Line(slice.At(true, from), slice.At(true, to), width, edge);
            }

            Line(slice.At(false, 0), slice.At(true, 0), width, edge);
            Line(slice.At(false, 1), slice.At(true, 1), width, edge);
        }

        /// <summary>Draws the batch.</summary>
        public void Dispose()
        {
            GL.End();
            GL.PopMatrix();
        }

        private void Paint(Color color) => GL.Color(linear ? color.linear : color);

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (except is { } hidden && hidden.Contains((a + b + c + d) / 4))
                return;
            Vertex(a);
            Vertex(b);
            Vertex(c);
            Vertex(d);
        }

        private void Vertex(Vector2 point) => GL.Vertex3(point.x * scale, point.y * scale, 0);
    }

    /// <summary>A slice of a ring round <paramref name="centre" />, its straight sides <paramref name="inset" /> inside the angles it spans.</summary>
    public readonly struct RingSlice(Vector2 centre, float from, float sweep, float inner, float outer, float inset)
    {
        /// <summary>The angle it spans.</summary>
        public float Sweep => sweep;

        /// <summary>The point <paramref name="part" /> of the way round its outer or inner edge.</summary>
        public Vector2 At(bool atOuter, float part)
        {
            var radius = atOuter ? outer : inner;
            var side = Mathf.Asin(Mathf.Min(1, inset / radius)) * Mathf.Rad2Deg;
            return OnCircle(centre, radius, Mathf.Lerp(from + side, from + sweep - side, part));
        }
    }
}
