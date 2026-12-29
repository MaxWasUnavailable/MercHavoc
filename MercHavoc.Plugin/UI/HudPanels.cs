using System;
using System.Collections.Generic;
using Hud;
using MercHavoc.Core.Contracts;
using TMPro;
using UI.Dialogue;
using UI.TacRadar;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The panels of the game's mission HUD on the screen: the health and objectives at the top left, the combat log and the
///     radar at the top right, the comms box while it shows and, at the bottom right, the weapon rows with the key hints and
///     the support rows on top of them (<see cref="SupportRows" />), each the box around the graphics it shows, in pixels of
///     the reference screen (<see cref="MenuStyle.ReferenceHeight" />) from its top left. The graphics are looked up once a
///     second, as rows come and go. Panels found are kept; the others are looked up as <see cref="PanelLookups" /> says.
/// </summary>
internal sealed class HudPanels
{
    private const float RefreshSeconds = 1f;

    // The comms box's place in _panels.
    private const int CommsPanel = 4;

    private static readonly Vector3[] Corners = new Vector3[4];

    private static int _sceneLoads;

    private readonly Panel[] _panels =
    [
        new(() => Parent(Object.FindAnyObjectByType<HudHealthBarHandler>()), true),
        new(() => Parent(Object.FindAnyObjectByType<TacRadarHandler>()), true),
        new(() => Own(Object.FindAnyObjectByType<HudWeaponGroupsManager>(FindObjectsInactive.Include)), false),
        new(() => Own(Object.FindAnyObjectByType<HudWeaponDisplayHandler>(FindObjectsInactive.Include)), false),
        new(() => Own(Object.FindAnyObjectByType<DialogueBoxHandler>(FindObjectsInactive.Include)), false)
    ];

    private readonly List<ScreenBox> _boxes = [];
    private readonly PanelLookups _lookups = new();
    private float _refreshed = float.MinValue;

    static HudPanels() => SceneManager.sceneLoaded += (_, _) => _sceneLoads++;

    /// <summary>The boxes of the panels shown, as of the last <see cref="Read" />.</summary>
    public IReadOnlyList<ScreenBox> Boxes => _boxes;

    /// <summary>The box of the comms box as of the last <see cref="Read" />; null while it doesn't show.</summary>
    public ScreenBox? CommsBox { get; private set; }

    /// <summary>Reads where the panels are.</summary>
    public void Read()
    {
        var now = Time.unscaledTime;
        if (now >= _refreshed + RefreshSeconds)
        {
            _refreshed = now;
            var search = _lookups.Due(_sceneLoads);
            if (search != PanelSearch.None)
                foreach (var panel in _panels)
                    if (search == PanelSearch.All || panel.ShownOnly)
                        panel.Find();
            foreach (var panel in _panels)
                panel.Refresh();
        }

        _boxes.Clear();
        var scale = Screen.height / MenuStyle.ReferenceHeight;
        CommsBox = null;
        foreach (var panel in _panels)
            if (panel.Box(scale) is { } box)
            {
                _boxes.Add(box);
                if (panel == _panels[CommsPanel])
                    CommsBox = box;
            }
    }

    /// <summary>The box of <paramref name="part" />, which is on a canvas, in pixels of the reference screen.</summary>
    public static ScreenBox BoxOf(RectTransform part) => BoxOf(part, part.GetComponentInParent<Canvas>(true), Screen.height / MenuStyle.ReferenceHeight);

    private static ScreenBox BoxOf(RectTransform part, Canvas canvas, float scale)
    {
        var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        part.GetWorldCorners(Corners);
        var min = RectTransformUtility.WorldToScreenPoint(camera, Corners[0]);
        var max = RectTransformUtility.WorldToScreenPoint(camera, Corners[2]);
        return new ScreenBox(min.x / scale, (Screen.height - max.y) / scale, (max.x - min.x) / scale, (max.y - min.y) / scale);
    }

    private static Transform? Parent(Component? handler) => handler == null ? null : handler.transform.parent;

    private static Transform? Own(Component? handler) => handler == null ? null : handler.transform;

    // A panel: its root, found by find among shown objects only when shownOnly, and the graphics under it.
    private sealed class Panel(Func<Transform?> find, bool shownOnly)
    {
        private readonly List<Graphic> _graphics = [];
        private Transform? _root;

        public bool ShownOnly { get; } = shownOnly;

        // Looks up the root unless it is found.
        public void Find()
        {
            if (_root == null)
                _root = find();
        }

        public void Refresh()
        {
            _graphics.Clear();
            if (_root != null)
                _root.GetComponentsInChildren(true, _graphics);
        }

        // The box around the graphics shown, or null while none is.
        public ScreenBox? Box(float scale)
        {
            ScreenBox? box = null;
            foreach (var graphic in _graphics)
            {
                if (graphic == null || !graphic.isActiveAndEnabled || graphic.color.a <= 0f || graphic is TMP_Text { text.Length: 0 })
                    continue;
                var canvas = graphic.canvas;
                if (canvas == null)
                    continue;
                var shown = BoxOf(graphic.rectTransform, canvas, scale);
                box = box is { } so ? so.Union(shown) : shown;
            }

            return box;
        }
    }
}
