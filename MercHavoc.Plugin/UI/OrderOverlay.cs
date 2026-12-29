using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Gui;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.GameMode;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     Draws the order markers (<see cref="OrderMarkers" />), on the ground or on the open tac map with the squad's section of
///     its legend (<see cref="MapLegend" />), and, over them, the open order wheel: a slice per order and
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
    private const float DotSize = 5f;
    private const float DotStep = 7f;
    private const float ShapeLabelUp = 9f;
    private const float ShapeDotsDown = 9f;
    private const int Dots = 3;

    private static readonly Color Fill = new(0f, 0f, 0f, 0.72f);
    private static readonly Color DisabledFill = new(0f, 0f, 0f, 0.6f);
    private static readonly Color Divider = new(1f, 1f, 1f, 0.35f);

    private readonly GroundMarkers _ground = new();
    private readonly MapMarkers _mapped = new();
    private readonly MapLegend _legend = new();
    private readonly HudPanels _panels = new();
    private GuiGuard _guard = null!;
    private GuiGuard _legendGuard = null!;
    private (Addressee Addressed, string Key, string Text) _footer = (default, "", "");

    /// <summary>The open wheel; null while only the markers show.</summary>
    public OpenWheel? Wheel { get; set; }

    /// <summary>The open tac map, which the orders show on; null for the ground.</summary>
    public MapView? Map { get; set; }

    /// <summary>Where the pointer is on the reference screen.</summary>
    public Vector2 Pointer { get; set; }

    /// <summary>Sets the overlay up, hidden.</summary>
    public void Initialize(ILogger logger)
    {
        useGUILayout = false;
        _guard = new GuiGuard(logger, "the order wheel", Draw);
        _legendGuard = new GuiGuard(logger, "the squad in the tac map's legend", () => _legend.Draw(MenuStyle.Begin().Style, Map!.Legend, Wheel == null));
        enabled = false;
    }

    private void OnGUI()
    {
        // Behind the squad strip, which the markers of units under it would cover.
        GUI.depth = 1;
        if (Map != null)
            _legendGuard.Run();
        if (Event.current.type == EventType.Repaint)
            _guard.Run();
    }

    private void Draw()
    {
        var camera = Camera.main;
        if (camera == null)
            return;
        var (style, _) = MenuStyle.Begin();
        IOrderView view = Map != null ? Map : new HudView(camera);
        if (Map != null)
        {
            // The comms box is over the map.
            _panels.Read();
            _mapped.Covered = _panels.CommsBox is { } comms ? new Rect((float)comms.X, (float)comms.Y, (float)comms.Width, (float)comms.Height) : null;
            _mapped.Draw(style, Map, Wheel);
        }
        else
            _ground.Draw(style, view, Wheel != null || SquadKeys.AddressNext.IsPressed(), Wheel);
        if (Wheel is { Turning: false } wheel)
            DrawWheel(style, wheel, view.Of(wheel.Spot.At));
        // The map covers the game's own pointer.
        if (Wheel is { Turning: false } || Map != null && Map.Covers(Pointer))
            DrawPointer();
    }

    private void DrawPointer()
    {
        using var shapes = HudShapes.Begin();
        shapes.Diamond(Pointer, PointerSize, 2 * Edge + 1, HudPaint.Outline);
        shapes.Diamond(Pointer, PointerSize, Edge, Color.white);
    }

    private void DrawWheel(MenuStyle style, OpenWheel wheel, Vector2 spot)
    {
        var centre = wheel.Centre;
        var shown = wheel.On is { Order: SquadOrder.TakePosition } && wheel.Allows(OrderWheelLayout.Shapes[0].Item);
        using (var shapes = HudShapes.Begin())
        {
            foreach (var slice in OrderWheelLayout.Slices)
            {
                var allowed = wheel.Allows(slice.Item);
                var current = slice.Item.Stance is { } stance && stance == wheel.Stance;
                shapes.Slice(new HudShapes.RingSlice(centre, (float)slice.From, (float)slice.Sweep, (float)slice.Inner + Inset, (float)slice.Outer, Inset),
                    !allowed ? DisabledFill : IsOn(wheel, slice.Item) ? Color.white : Fill,
                    !allowed ? MenuStyle.DisabledColor : current ? MenuStyle.AccentColor : Color.white, allowed ? Edge : ThinEdge);
            }

            foreach (var edge in OrderWheelLayout.GroupEdges)
                shapes.Line(HudShapes.OnCircle(centre, (float)OrderWheelLayout.RingRadius + Inset, (float)edge),
                    HudShapes.OnCircle(centre, (float)OrderWheelLayout.Radius + (shown ? 0f : DividerReach), (float)edge), ThinEdge, Divider);
            if (shown)
                DrawShapes(shapes, wheel);

            var cross = wheel.Spot.Enemy is { Exists: true } ? MenuStyle.ErrorColor : Color.white;
            foreach (var way in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
                shapes.Line(spot + way * CrossGap, spot + way * CrossArm, Edge, cross);
        }

        foreach (var slice in OrderWheelLayout.Slices)
        {
            var allowed = wheel.Allows(slice.Item);
            var color = !allowed ? MenuStyle.DisabledColor
                : IsOn(wheel, slice.Item) ? Color.black
                : slice.Item.Stance is { } stance && stance == wheel.Stance ? MenuStyle.AccentColor : Color.white;
            var top = centre.y + (float)slice.LabelY - slice.Label.Count * LabelLine / 2;
            for (var i = 0; i < slice.Label.Count; i++)
                HudPaint.Label(new Rect(centre.x + (float)slice.LabelX - LabelWidth / 2, top + i * LabelLine, LabelWidth, LabelLine), slice.Label[i],
                    slice.Item.Stance == null ? style.WheelOrder : style.WheelStance, color);
        }

        if (shown)
            foreach (var slice in OrderWheelLayout.Shapes)
                HudPaint.Label(new Rect(centre.x + (float)slice.LabelX - LabelWidth / 2, centre.y + (float)slice.LabelY - ShapeLabelUp - LabelLine / 2, LabelWidth, LabelLine),
                    slice.Label[0], style.WheelStance, slice.Item.Shape == Picked(wheel) ? Color.black : Color.white);

        HudPaint.Text(new Rect(centre.x - FooterWidth / 2, centre.y + (float)OrderWheelLayout.Radius + 6, FooterWidth, FooterHeight - 6), Footer(wheel.Addressed),
            style.HudCaption, MenuStyle.AccentColor);
    }

    // The shapes beyond Take position, each with three dots standing in it.
    private static void DrawShapes(HudShapes.Batch shapes, OpenWheel wheel)
    {
        foreach (var slice in OrderWheelLayout.Shapes)
        {
            var picked = slice.Item.Shape == Picked(wheel);
            shapes.Slice(new HudShapes.RingSlice(wheel.Centre, (float)slice.From, (float)slice.Sweep, (float)slice.Inner + Inset, (float)slice.Outer, Inset),
                picked ? Color.white : Fill, Color.white, Edge);
            var post = new SquadPost(default, System.Numerics.Vector2.UnitY, OrderTerms.Of(slice.Item.Shape!.Value), DotStep);
            var dots = Enumerable.Range(0, Dots).Select(i => post.Place(i, Dots)).ToList();
            var middle = (dots.Min(dot => dot.Y) + dots.Max(dot => dot.Y)) / 2;
            foreach (var dot in dots)
            {
                var at = wheel.Centre + new Vector2((float)slice.LabelX + dot.X, (float)slice.LabelY + ShapeDotsDown - (dot.Y - middle));
                shapes.Line(at + Vector2.left * DotSize / 2, at + Vector2.right * DotSize / 2, DotSize, picked ? Color.black : Color.white);
            }
        }
    }

    // The shape a position would be taken in.
    private static SquadShape Picked(OpenWheel wheel) => wheel.On?.Shape ?? OrderWheel.Shape;

    // Take position stays lit while the pointer is on one of its shapes.
    private static bool IsOn(OpenWheel wheel, WheelItem item) => wheel.On is { } on && (item == on || on.Shape != null && item.Order == on.Order);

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
