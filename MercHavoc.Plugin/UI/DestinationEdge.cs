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
///     of its units has to go below it, or above it at the bottom edge, over a dark shadow. The mark slides along the edge
///     clear of the HUD's panels (<see cref="HudPanels" />), the squad strip and the contract tab, and its label stays on the
///     screen. A destination on the screen shows nothing.
/// </summary>
internal sealed class DestinationEdge
{
    private const float Inset = 32f;
    private const float MarkSize = 20f;
    private const float Rim = 2f;

    // Twice the inset, so at a side edge the label stays on the screen centred under the mark; longer text overflows it evenly.
    private const float LabelWidth = 2 * Inset;
    private const float Shadow = 1.5f;
    private const float Clearance = 6f;

    private readonly List<Destination> _destinations = [];
    private readonly Dictionary<int, string> _distances = new();
    private readonly HudPanels _panels = new();
    private readonly List<ScreenBox> _keepOut = [];

    /// <summary>The destinations to mark.</summary>
    public int Count => _destinations.Count;

    /// <summary>Forgets the destinations.</summary>
    public void Clear() => _destinations.Clear();

    /// <summary>
    ///     Marks the destination at <paramref name="world" /> with <paramref name="sprite" />, its lead
    ///     <paramref name="meters" /> from home; once per place. Reads where the HUD's panels are.
    /// </summary>
    public void Add(Vector2 world, Sprite sprite, int meters)
    {
        if (_destinations.Count == 0)
            _panels.Read();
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

    /// <summary>
    ///     Draws the marks of the destinations off the screen, on the repaint pass with the GUI scaled by
    ///     <see cref="MenuStyle.Begin" />, clear of the squad strip at <paramref name="strip" /> (none while it isn't drawn).
    /// </summary>
    public void Draw(MenuStyle style, float screenWidth, StripBox? strip)
    {
        var camera = Camera.main;
        if (camera == null)
            return;

        _keepOut.Clear();
        for (var i = 0; i < _panels.Boxes.Count; i++)
            _keepOut.Add(_panels.Boxes[i]);
        if (strip != null)
            _keepOut.Add(new ScreenBox(strip.X, strip.Y, strip.Width, strip.Height));
        if (ContractTab.Shown is { } tab)
            _keepOut.Add(tab);

        const float height = MenuStyle.ReferenceHeight;
        var scale = Screen.height / height;
        var line = (float)SquadStripLayout.LineHeight;
        foreach (var destination in _destinations)
        {
            if (destination.Texture == null)
                continue;
            var screen = camera.WorldToScreenPoint(destination.World);
            if (EdgePin.Of(screenWidth, height, Inset, screen.x / scale, (Screen.height - screen.y) / scale) is not { } pinned)
                continue;

            var labelY = pinned.Side == ScreenSide.Bottom ? -MarkSize / 2 - Rim - line : MarkSize / 2 + Rim;
            var footprint = new ScreenBox(-LabelWidth / 2 - Clearance, Mathf.Min(labelY, -MarkSize / 2 - Rim) - Clearance, LabelWidth + 2 * Clearance,
                MarkSize + 2 * Rim + line + 2 * Clearance);
            var pin = pinned.ClearOf(_keepOut, footprint, screenWidth, height, Inset);
            float x = (float)pin.X, y = (float)pin.Y;
            Mark(new Rect(x - MarkSize / 2 - Rim, y - MarkSize / 2 - Rim, MarkSize + 2 * Rim, MarkSize + 2 * Rim), destination, HudPaint.Outline);
            Mark(new Rect(x - MarkSize / 2, y - MarkSize / 2, MarkSize, MarkSize), destination, EscortGroup.DestinationColor);
            var label = new ScreenBox(x - LabelWidth / 2, y + labelY, LabelWidth, line).Inside(screenWidth, height);
            float labelX = (float)label.X, labelTop = (float)label.Y;
            HudPaint.Label(new Rect(labelX + Shadow, labelTop + Shadow, LabelWidth, line), destination.Distance, style.HudButton, HudPaint.Outline);
            HudPaint.Label(new Rect(labelX, labelTop, LabelWidth, line), destination.Distance, style.HudButton, EscortGroup.DestinationColor);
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
