using System.Collections.Generic;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Where the warning banners of the game's mission HUD lie, such as "Health Critical" (the critical, damaged and empty
///     indicators of <see cref="HudHealthBarHandler" />): the box of each of their graphics in pixels of the reference
///     screen (<see cref="MenuStyle.ReferenceHeight" />) from its top left, whether the banner shows or not. A banner's
///     tweens move it, so each box is the area its graphic has covered since the handler was found or the screen's size
///     changed. The handler is looked up once a second until found.
/// </summary>
[RequiresMember(typeof(HudHealthBarHandler), nameof(HudHealthBarHandler._criticalIndicator))]
[RequiresMember(typeof(HudHealthBarHandler), nameof(HudHealthBarHandler._healthCriticalIndicator))]
[RequiresMember(typeof(HudHealthBarHandler), nameof(HudHealthBarHandler._healthDamagedIndicator))]
[RequiresMember(typeof(HudHealthBarHandler), nameof(HudHealthBarHandler._armorCriticalIndicator))]
[RequiresMember(typeof(HudHealthBarHandler), nameof(HudHealthBarHandler._armorEmptyIndicator))]
[RequiresMember(typeof(HudHealthBarHandler), nameof(HudHealthBarHandler._shieldCriticalIndicator))]
[RequiresMember(typeof(HudHealthBarHandler), nameof(HudHealthBarHandler._shieldEmptyIndicator))]
internal sealed class WarningBanners
{
    private const float RefreshSeconds = 1f;
    private static readonly Vector3[] Corners = new Vector3[4];

    private readonly List<Graphic> _graphics = [];
    private readonly List<Graphic> _found = [];
    private readonly List<ScreenBox?> _covered = [];
    private readonly List<ScreenBox> _boxes = [];
    private Vector2Int _screen;
    private HudHealthBarHandler? _handler;
    private Canvas? _canvas;
    private float _looked = float.MinValue;

    /// <summary>The boxes of the banners' graphics; none while the HUD isn't found.</summary>
    public IReadOnlyList<ScreenBox> Read()
    {
        _boxes.Clear();
        if (!Features.IsEnabled(typeof(WarningBanners)))
            return _boxes;
        if (_handler == null && Time.unscaledTime >= _looked + RefreshSeconds)
            Find();
        if (_handler == null || _canvas == null)
            return _boxes;

        var screen = new Vector2Int(Screen.width, Screen.height);
        if (screen != _screen)
        {
            _screen = screen;
            for (var i = 0; i < _covered.Count; i++)
                _covered[i] = null;
        }

        var camera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        var scale = Screen.height / MenuStyle.ReferenceHeight;
        for (var i = 0; i < _graphics.Count; i++)
        {
            var graphic = _graphics[i];
            if (graphic == null)
                continue;
            graphic.rectTransform.GetWorldCorners(Corners);
            var min = RectTransformUtility.WorldToScreenPoint(camera, Corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, Corners[2]);
            var box = new ScreenBox(min.x / scale, (Screen.height - max.y) / scale, (max.x - min.x) / scale, (max.y - min.y) / scale);
            var covered = _covered[i] is { } so ? so.Union(box) : box;
            _covered[i] = covered;
            _boxes.Add(covered);
        }

        return _boxes;
    }

    private void Find()
    {
        _looked = Time.unscaledTime;
        _graphics.Clear();
        _covered.Clear();
        _handler = Object.FindAnyObjectByType<HudHealthBarHandler>();
        _canvas = _handler == null ? null : _handler.GetComponentInParent<Canvas>();
        if (_handler == null || _canvas == null)
            return;

        _canvas = _canvas.rootCanvas;
        Add(_handler._criticalIndicator);
        Add(_handler._healthCriticalIndicator);
        Add(_handler._healthDamagedIndicator);
        Add(_handler._armorCriticalIndicator);
        Add(_handler._armorEmptyIndicator);
        Add(_handler._shieldCriticalIndicator);
        Add(_handler._shieldEmptyIndicator);
    }

    private void Add(GameObject? indicator)
    {
        if (indicator == null)
            return;
        indicator.GetComponentsInChildren(true, _found);
        _graphics.AddRange(_found);
        foreach (var _ in _found)
            _covered.Add(null);
    }
}
