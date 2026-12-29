using System;
using System.Collections.Generic;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Squads;
using UI.TacMap;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The window of the game's tac map: as large as <see cref="TacMapLayout" /> has it, which the game draws at a pixel a unit,
///     and where it and what it marks are on the screen.
/// </summary>
/// <remarks>
///     The window is fitted as the map opens and when the screen's size changes. The game places its marks by the map's scale
///     (<c>TacMapHandler.CalculateImageScale</c>), which <c>TacMapHandlerPatch</c> has it take from here.
/// </remarks>
[Feature(FeatureName)]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._enabled))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._mapImage))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._resizeTransform))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._imageSize))]
[RequiresMember(typeof(TacMapHandler), nameof(TacMapHandler._markers))]
internal static class TacMapWindow
{
    /// <summary>The self-check feature of the tac map's size and of the orders on it.</summary>
    public const string FeatureName = "Tac map orders";

    private const string LegendName = "LegendPanel";

    private static TacMapHandler? _map;
    private static RectTransform? _legend;
    private static float? _scale;
    private static (int Width, int Height, float Canvas) _screen;
    private static MapView? _view;
    private static int _viewFrame = -1;

    /// <summary>The scale <paramref name="map" /> is drawn at in place of <paramref name="scale" />: the window's once it has been open.</summary>
    public static float ScaleOf(TacMapHandler map, float scale) => map == _map && _scale is { } fitted ? fitted : scale;

    /// <summary>Takes note of <paramref name="map" /> as the scene's, and fits its window if it is <paramref name="open" />.</summary>
    public static void Toggled(TacMapHandler map, bool open)
    {
        if (map != _map)
            (_map, _legend, _scale) = (map, map._resizeTransform == null ? null : map._resizeTransform.Find(LegendName) as RectTransform, null);
        _viewFrame = -1;
        if (open)
            Fit(map);
    }

    /// <summary>The world on the open map; null while it is closed.</summary>
    public static MapView? View()
    {
        if (_viewFrame == Time.frameCount)
            return _view;
        _viewFrame = Time.frameCount;
        return _view = _map != null && _map._enabled && _map.isActiveAndEnabled ? Read(_map) : null;
    }

    /// <summary>Fills <paramref name="into" /> with those of the <paramref name="enemies" /> the game's map has a mark to attack on: the one nearest to each mark.</summary>
    public static void Marked(IReadOnlyList<OrderTarget> enemies, HashSet<Transform> into)
    {
        into.Clear();
        if (_map == null)
            return;
        var attack = MarkPictures.Map(ObjectiveTask.Attack);
        foreach (var marker in _map._markers)
        {
            if (marker.MapMarker == null || !marker.MapMarker.Enabled || marker.MapMarker.MarkerTexture != attack)
                continue;
            var at = (Vector2)marker.MapMarker.transform.position;
            Transform? marked = null;
            var least = float.MaxValue;
            foreach (var enemy in enemies)
            {
                var distance = Vector2.Distance(at, new Vector2(enemy.Position.X, enemy.Position.Y));
                if (distance <= enemy.Reach && distance < least)
                    (marked, least) = (enemy.Root, distance);
            }

            if (marked != null)
                into.Add(marked);
        }
    }

    private static MapView? Read(TacMapHandler map)
    {
        if (map._mapImage == null || map._mapImage.sprite == null || _legend == null)
            return null;
        if (_screen != ScreenNow(_legend))
            Fit(map);
        return new MapView(HudPanels.BoxOf(map._mapImage.rectTransform), map._mapImage.sprite.textureRect.width, HudPanels.BoxOf(_legend));
    }

    // The canvas follows a new resolution a moment later, so its own scale counts too.
    private static (int, int, float) ScreenNow(Transform part) => (Screen.width, Screen.height, part.lossyScale.x);

    private static void Fit(TacMapHandler map)
    {
        var window = map._resizeTransform;
        if (window == null || map._mapImage == null || map._mapImage.sprite == null || _legend == null)
            return;
        _screen = ScreenNow(_legend);
        var size = map._mapImage.sprite.textureRect.size;
        var (box, legend) = (HudPanels.BoxOf(window), HudPanels.BoxOf(_legend));
        var fit = TacMapLayout.Fit(size.x, size.y, box.X - legend.X, Screen.width * MenuStyle.ReferenceHeight / Screen.height);
        var units = window.rect.width / (float)box.Width;
        var scale = (float)fit.Scale * units;
        window.sizeDelta = size * scale + new Vector2(0, (float)TacMapLayout.HeaderHeight * units);
        legend = HudPanels.BoxOf(_legend);
        window.anchoredPosition += new Vector2((float)(fit.X - legend.X), (float)(legend.Y - fit.Y)) * units;
        map._imageSize = map._mapImage.rectTransform.rect.size;
        // The marks move to the new scale at once; the game places them again on its next update.
        var grown = scale / (_scale ?? 1f);
        foreach (var marker in map._markers)
            if (marker.RectTransform != null)
                marker.RectTransform.anchoredPosition *= grown;
        _scale = scale;
    }
}
