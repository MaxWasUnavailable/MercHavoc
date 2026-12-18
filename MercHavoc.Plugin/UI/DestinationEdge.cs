using System.Collections.Generic;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The escort's destinations off the screen, drawn by the squad strip: each its radar mark (the green diamond) pinned
///     inside the screen's edge on the way from the screen's centre to it (<see cref="EdgePin" />), with the meters the lead
///     of its units has to go below it, or above it at the bottom edge, over a dark shadow. A destination on the screen shows nothing.
/// </summary>
internal sealed class DestinationEdge
{
    private const float Inset = 32f;
    private const float MarkSize = 20f;
    private const float Rim = 2f;
    private const float LabelWidth = 80f;
    private const float Shadow = 1.5f;

    private readonly List<Destination> _destinations = [];
    private readonly Dictionary<int, string> _distances = new();

    /// <summary>The destinations to mark.</summary>
    public int Count => _destinations.Count;

    /// <summary>Forgets the destinations.</summary>
    public void Clear() => _destinations.Clear();

    /// <summary>
    ///     Marks the destination at <paramref name="world" /> with <paramref name="sprite" />, its lead
    ///     <paramref name="meters" /> from home; once per place.
    /// </summary>
    public void Add(Vector2 world, Sprite sprite, int meters)
    {
        foreach (var destination in _destinations)
            if (destination.World == world)
                return;
        if (sprite.packed && sprite.packingMode == SpritePackingMode.Tight)
            return;
        if (!_distances.TryGetValue(meters, out var distance))
            _distances[meters] = distance = EscortReadout.Distance(meters);
        var texture = sprite.texture;
        var area = sprite.textureRect;
        _destinations.Add(new Destination(world, texture,
            new Rect(area.x / texture.width, area.y / texture.height, area.width / texture.width, area.height / texture.height), distance));
    }

    /// <summary>Draws the marks of the destinations off the screen, on the repaint pass with the GUI scaled by <see cref="MenuStyle.Begin" />.</summary>
    public void Draw(MenuStyle style, float screenWidth)
    {
        var camera = Camera.main;
        if (camera == null)
            return;

        var scale = Screen.height / MenuStyle.ReferenceHeight;
        foreach (var destination in _destinations)
        {
            var screen = camera.WorldToScreenPoint(destination.World);
            if (EdgePin.Of(screenWidth, MenuStyle.ReferenceHeight, Inset, screen.x / scale, (Screen.height - screen.y) / scale) is not { } pin)
                continue;

            float x = (float)pin.X, y = (float)pin.Y;
            Mark(new Rect(x - MarkSize / 2 - Rim, y - MarkSize / 2 - Rim, MarkSize + 2 * Rim, MarkSize + 2 * Rim), destination, HudPaint.Outline);
            Mark(new Rect(x - MarkSize / 2, y - MarkSize / 2, MarkSize, MarkSize), destination, EscortGroup.DestinationColor);
            var line = (float)SquadStripLayout.LineHeight;
            var labelY = pin.Side == ScreenSide.Bottom ? y - MarkSize / 2 - Rim - line : y + MarkSize / 2 + Rim;
            HudPaint.Label(new Rect(x - LabelWidth / 2 + Shadow, labelY + Shadow, LabelWidth, line), destination.Distance, style.HudButton, HudPaint.Outline);
            HudPaint.Label(new Rect(x - LabelWidth / 2, labelY, LabelWidth, line), destination.Distance, style.HudButton, EscortGroup.DestinationColor);
        }
    }

    private static void Mark(Rect rect, Destination destination, Color color)
    {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTextureWithTexCoords(rect, destination.Texture, destination.Coords);
        GUI.color = previous;
    }

    private readonly struct Destination(Vector2 world, Texture2D texture, Rect coords, string distance)
    {
        public readonly Vector2 World = world;
        public readonly Texture2D Texture = texture;
        public readonly Rect Coords = coords;
        public readonly string Distance = distance;
    }
}
