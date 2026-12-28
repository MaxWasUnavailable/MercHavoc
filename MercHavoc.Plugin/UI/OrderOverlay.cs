using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Draws the order markers (<see cref="OrderMarkers" />) and, over them, the open order wheel: a slice per order and
///     stance, white under the pointer, dark grey if it can't be given, the addressee's stance in the accent colour, faint lines
///     between the groups of orders, a cross on the spot orders are given at, a small diamond where the pointer is and below
///     the wheel whom the orders go to. It is enabled only while there is something to draw.
/// </summary>
internal sealed class OrderOverlay : MonoBehaviour
{
    /// <summary>The height of the line below the wheel.</summary>
    public const float FooterHeight = 34f;

    private const float Edge = 2f;
    private const float ThinEdge = 1f;
    private const float Inset = 3f;
    private const float LabelLine = 20f;
    private const float LabelWidth = 120f;
    private const float FooterWidth = 400f;
    private const float DividerReach = 10f;
    private const float CrossArm = 9f;
    private const float CrossGap = 3f;
    private const float PointerSize = 5f;

    private static readonly Color Fill = new(0f, 0f, 0f, 0.72f);
    private static readonly Color DisabledFill = new(0f, 0f, 0f, 0.6f);
    private static readonly Color Divider = new(1f, 1f, 1f, 0.35f);

    private readonly OrderMarkers _markers = new();
    private GuiGuard _guard = null!;
    private (Addressee Addressed, string Key, string Text) _footer = (default, "", "");

    /// <summary>The open wheel; null while only the markers show.</summary>
    public OpenWheel? Wheel { get; set; }

    /// <summary>Sets the overlay up, hidden.</summary>
    public void Initialize(ILogger logger)
    {
        useGUILayout = false;
        _guard = new GuiGuard(logger, "the order wheel", Draw);
        enabled = false;
    }

    private void OnGUI()
    {
        // Behind the squad strip, which the markers of units under it would cover.
        GUI.depth = 1;
        if (Event.current.type == EventType.Repaint)
            _guard.Run();
    }

    private void Draw()
    {
        var camera = Camera.main;
        if (camera == null)
            return;
        var (style, _) = MenuStyle.Begin();
        var view = new HudView(camera);
        _markers.Draw(style, view, Wheel != null || SquadKeys.AddressNext.IsPressed());
        if (Wheel is { } wheel)
            DrawWheel(style, wheel, view.Of(wheel.Spot.At));
    }

    private void DrawWheel(MenuStyle style, OpenWheel wheel, Vector2 spot)
    {
        var centre = wheel.Centre;
        using (var shapes = HudShapes.Begin())
        {
            foreach (var slice in OrderWheelLayout.Slices)
            {
                var allowed = wheel.Allows(slice.Item);
                var current = slice.Item.Stance is { } stance && stance == wheel.Stance;
                shapes.Slice(new HudShapes.RingSlice(centre, (float)slice.From, (float)slice.Sweep, (float)slice.Inner + Inset, (float)slice.Outer, Inset),
                    !allowed ? DisabledFill : slice.Item == wheel.On ? Color.white : Fill,
                    !allowed ? MenuStyle.DisabledColor : current ? MenuStyle.AccentColor : Color.white, allowed ? Edge : ThinEdge);
            }

            foreach (var edge in OrderWheelLayout.GroupEdges)
                shapes.Line(HudShapes.OnCircle(centre, (float)OrderWheelLayout.RingRadius + Inset, (float)edge),
                    HudShapes.OnCircle(centre, (float)OrderWheelLayout.Radius + DividerReach, (float)edge), ThinEdge, Divider);

            var cross = wheel.Spot.Enemy is { Exists: true } ? MenuStyle.ErrorColor : Color.white;
            foreach (var way in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
                shapes.Line(spot + way * CrossGap, spot + way * CrossArm, Edge, cross);
        }

        foreach (var slice in OrderWheelLayout.Slices)
        {
            var allowed = wheel.Allows(slice.Item);
            var color = !allowed ? MenuStyle.DisabledColor
                : slice.Item == wheel.On ? Color.black
                : slice.Item.Stance is { } stance && stance == wheel.Stance ? MenuStyle.AccentColor : Color.white;
            var top = centre.y + (float)slice.LabelY - slice.Label.Count * LabelLine / 2;
            for (var i = 0; i < slice.Label.Count; i++)
                HudPaint.Label(new Rect(centre.x + (float)slice.LabelX - LabelWidth / 2, top + i * LabelLine, LabelWidth, LabelLine), slice.Label[i],
                    slice.Item.Stance == null ? style.WheelOrder : style.WheelStance, color);
        }

        using (var shapes = HudShapes.Begin())
        {
            shapes.Diamond(wheel.Pointer, PointerSize, 2 * Edge + 1, HudPaint.Outline);
            shapes.Diamond(wheel.Pointer, PointerSize, Edge, Color.white);
        }

        HudPaint.Text(new Rect(centre.x - FooterWidth / 2, centre.y + (float)OrderWheelLayout.Radius + 6, FooterWidth, FooterHeight - 6), Footer(wheel.Addressed),
            style.HudCaption, MenuStyle.AccentColor);
    }

    // Whom orders go to, with the key that addresses the next.
    private string Footer(Addressee addressed)
    {
        var key = SquadKeys.KeyOf(SquadKeys.AddressNext);
        if (_footer.Text != "" && _footer.Addressed == addressed && _footer.Key == key)
            return _footer.Text;
        var name = addressed.IsEscort ? "Escort"
            : addressed.UnitId is { } id ? ActiveOutfit.Company?.Units.FirstOrDefault(u => u.Id == id)?.ToString() ?? $"#{id}"
            : "All";
        _footer = (addressed, key, $"{name} ({key})");
        return _footer.Text;
    }
}
