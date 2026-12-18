using System.Collections.Generic;
using Hud;
using MercHavoc.Core.Contracts;
using TMPro;
using UI.Dialogue;
using UI.TacRadar;
using UnityEngine;
using UnityEngine.UI;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The panels of the game's mission HUD on the screen: the health and objectives at the top left, the support list at the
///     bottom left, the combat log and the radar at the top right, the comms box while it shows and the weapon rows at the
///     bottom right, each the box
///     around the graphics it shows, in pixels of the reference screen (<see cref="MenuStyle.ReferenceHeight" />) from its
///     top left. The panels and their graphics are looked up once a second, as rows come and go; panels found are kept.
/// </summary>
internal sealed class HudPanels
{
    private const float RefreshSeconds = 1f;
    private static readonly Vector3[] Corners = new Vector3[4];

    private readonly Panel[] _panels = [new(), new(), new(), new(), new(), new()];
    private readonly List<ScreenBox> _boxes = [];
    private float _refreshed = float.MinValue;

    /// <summary>The boxes of the panels shown, as of the last <see cref="Read" />.</summary>
    public IReadOnlyList<ScreenBox> Boxes => _boxes;

    /// <summary>Reads where the panels are.</summary>
    public void Read()
    {
        var now = Time.unscaledTime;
        if (now >= _refreshed + RefreshSeconds)
        {
            _refreshed = now;
            Find();
            foreach (var panel in _panels)
                panel.Refresh();
        }

        _boxes.Clear();
        var scale = Screen.height / MenuStyle.ReferenceHeight;
        foreach (var panel in _panels)
            if (panel.Box(scale) is { } box)
                _boxes.Add(box);
    }

    // Looks up the panels while one isn't found yet or went with its scene.
    private void Find()
    {
        if (AllFound())
            return;

        var health = Object.FindAnyObjectByType<HudHealthBarHandler>();
        _panels[0].Root = health == null ? null : health.transform.parent;
        var radar = Object.FindAnyObjectByType<TacRadarHandler>();
        _panels[1].Root = radar == null ? null : radar.transform.parent;
        var support = Object.FindAnyObjectByType<HudSupportListHandler>(FindObjectsInactive.Include);
        _panels[2].Root = support == null ? null : support.transform;
        var groups = Object.FindAnyObjectByType<HudWeaponGroupsManager>(FindObjectsInactive.Include);
        _panels[3].Root = groups == null ? null : groups.transform;
        var weapons = Object.FindAnyObjectByType<HudWeaponDisplayHandler>(FindObjectsInactive.Include);
        _panels[4].Root = weapons == null ? null : weapons.transform;
        var comms = Object.FindAnyObjectByType<DialogueBoxHandler>(FindObjectsInactive.Include);
        _panels[5].Root = comms == null ? null : comms.transform;
    }

    private bool AllFound()
    {
        foreach (var panel in _panels)
            if (!panel.Found)
                return false;
        return true;
    }

    // A panel: its root and the graphics under it.
    private sealed class Panel
    {
        private readonly List<Graphic> _graphics = [];

        public Transform? Root { private get; set; }

        public bool Found => Root != null;

        public void Refresh()
        {
            _graphics.Clear();
            if (Root != null)
                Root.GetComponentsInChildren(true, _graphics);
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
