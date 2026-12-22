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
///     The panels of the game's mission HUD on the screen: the health and objectives at the top left, the support list at the
///     bottom left, the combat log and the radar at the top right, the comms box while it shows and the weapon rows at the
///     bottom right, each the box
///     around the graphics it shows, in pixels of the reference screen (<see cref="MenuStyle.ReferenceHeight" />) from its
///     top left. The graphics are looked up once a second, as rows come and go. Panels found are kept; the others are looked
///     up as <see cref="PanelLookups" /> says.
/// </summary>
internal sealed class HudPanels
{
    private const float RefreshSeconds = 1f;

    private static readonly Vector3[] Corners = new Vector3[4];

    private static int _sceneLoads;

    private readonly Panel[] _panels =
    [
        new(() => Parent(Object.FindAnyObjectByType<HudHealthBarHandler>()), true),
        new(() => Parent(Object.FindAnyObjectByType<TacRadarHandler>()), true),
        new(() => Own(Object.FindAnyObjectByType<HudSupportListHandler>(FindObjectsInactive.Include)), false),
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
        foreach (var panel in _panels)
            if (panel.Box(scale) is { } box)
                _boxes.Add(box);
    }

    private static Transform? Parent(Component? handler) => handler == null ? null : handler.transform.parent;

    private static Transform? Own(Component? handler) => handler == null ? null : handler.transform;

    /// <summary>A panel: its root, found by <paramref name="find" /> among shown objects only when <paramref name="shownOnly" />, and the graphics under it.</summary>
    internal sealed class Panel(Func<Transform?> find, bool shownOnly)
    {
        private readonly List<Graphic> _graphics = [];
        private Transform? _root;

        /// <summary>Whether it is found only while it is shown.</summary>
        public bool ShownOnly { get; } = shownOnly;

        /// <summary>Looks up the root unless it is found.</summary>
        public void Find()
        {
            if (_root == null)
                _root = find();
        }

        /// <summary>Looks up the graphics.</summary>
        public void Refresh()
        {
            _graphics.Clear();
            if (_root != null)
                _root.GetComponentsInChildren(true, _graphics);
        }

        /// <summary>The box around the graphics shown, on a screen <paramref name="scale" /> times the reference screen, or null while none is.</summary>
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
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                graphic.rectTransform.GetWorldCorners(Corners);
                var min = RectTransformUtility.WorldToScreenPoint(camera, Corners[0]);
                var max = RectTransformUtility.WorldToScreenPoint(camera, Corners[2]);
                var shown = new ScreenBox(min.x / scale, (Screen.height - max.y) / scale, (max.x - min.x) / scale, (max.y - min.y) / scale);
                box = box is { } so ? so.Union(shown) : shown;
            }

            return box;
        }
    }
}
