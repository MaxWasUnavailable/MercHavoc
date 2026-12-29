using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Squads;

/// <summary>What a slice of the order wheel gives: an order, the shape of a position or a stance.</summary>
public readonly record struct WheelItem
{
    /// <summary>The order, or null for a stance.</summary>
    public SquadOrder? Order { get; private init; }

    /// <summary>The stance, or null for an order.</summary>
    public SquadStance? Stance { get; private init; }

    /// <summary>The shape a position is taken in, or null for the one picked last and for any other item.</summary>
    public SquadShape? Shape { get; private init; }

    /// <summary>The item that takes a position in <paramref name="shape" />.</summary>
    public static WheelItem Of(SquadShape shape) => new() { Order = SquadOrder.TakePosition, Shape = shape };

    /// <summary>The item that gives <paramref name="order" />.</summary>
    public static WheelItem Of(SquadOrder order) => new() { Order = order };

    /// <summary>The item that gives <paramref name="stance" />.</summary>
    public static WheelItem Of(SquadStance stance) => new() { Stance = stance };

    /// <summary>The item's name for the player.</summary>
    public override string ToString() => Shape is { } shape ? shape.ToString() : Order is { } order ? OrderReadout.Name(order) : Stance is { } stance ? OrderReadout.Name(stance) : "";
}

/// <summary>A slice of a ring of the order wheel; angles are in degrees clockwise from the top.</summary>
/// <param name="Item">What it gives.</param>
/// <param name="From">Where it begins.</param>
/// <param name="Sweep">How far it reaches round.</param>
/// <param name="Inner">Its inner radius.</param>
/// <param name="Outer">Its outer radius.</param>
/// <param name="LabelX">The middle of its label, right of the wheel's centre.</param>
/// <param name="LabelY">The middle of its label, below the wheel's centre.</param>
public sealed record WheelSlice(WheelItem Item, double From, double Sweep, double Inner, double Outer, double LabelX, double LabelY)
{
    /// <summary>Its label, a line per word of an order.</summary>
    public IReadOnlyList<string> Label { get; } = Item.ToString().Split(' ');

    /// <summary>True if the direction <paramref name="degrees" /> lies in it.</summary>
    public bool Holds(double degrees) => (degrees - From + 360) % 360 < Sweep;
}

/// <summary>
///     The order wheel, in pixels of the reference screen from its centre: the seven orders in equal slices of the outer ring
///     and the three stances in the inner one. The orders stand in groups over the stance they go with: Follow and Take
///     position over Evasive, Engage, Flank and Focus Fire over Aggressive, Hold and Guard over Defensive. Take Position and
///     Engage meet at the top. Nothing is picked in the hub. Beyond Take Position lie the four shapes of a position.
/// </summary>
public static class OrderWheelLayout
{
    /// <summary>The wheel's radius.</summary>
    public const double Radius = 178;

    /// <summary>The outer radius of the shapes beyond Take Position.</summary>
    public const double ShapeRadius = 228;

    /// <summary>The radius between the stances and the orders.</summary>
    public const double RingRadius = 104;

    /// <summary>The radius of the hub.</summary>
    public const double HubRadius = 26;

    private const double OrderLabelRadius = 144;
    private const double StanceLabelRadius = 62;

    private static readonly SquadOrder[] Clockwise =
        [SquadOrder.Engage, SquadOrder.Flank, SquadOrder.FocusFire, SquadOrder.Hold, SquadOrder.Guard, SquadOrder.Follow, SquadOrder.TakePosition];

    private static readonly double OrderSweep = 360.0 / Clockwise.Length;

    /// <summary>The slices of both rings.</summary>
    public static IReadOnlyList<WheelSlice> Slices { get; } =
    [
        ..Clockwise.Select((order, i) => Slice(WheelItem.Of(order), i * OrderSweep, OrderSweep, RingRadius, Radius, OrderLabelRadius, (i + 0.5) * OrderSweep)),
        // The labels at the top stand off the line between them, where the ring is wide enough for them.
        Slice(WheelItem.Of(SquadStance.Aggressive), 0, 120, HubRadius, RingRadius, StanceLabelRadius, 52),
        Slice(WheelItem.Of(SquadStance.Defensive), 120, 120, HubRadius, RingRadius, StanceLabelRadius, 180),
        Slice(WheelItem.Of(SquadStance.Evasive), 240, 120, HubRadius, RingRadius, StanceLabelRadius, 308)
    ];

    /// <summary>The shapes of a position, beyond Take Position while the pointer is on it or on them (<see cref="WheelPointer" />).</summary>
    public static IReadOnlyList<WheelSlice> Shapes { get; } = ShapeSlices().ToList();

    /// <summary>Where one group of orders ends and the next begins, in degrees clockwise from the top.</summary>
    public static IReadOnlyList<double> GroupEdges { get; } = [0, 3 * OrderSweep, 5 * OrderSweep];

    /// <summary>
    ///     The item at a point <paramref name="right" /> of the wheel's centre and <paramref name="down" /> from it: a stance in the
    ///     inner ring, an order anywhere further out; null in the hub.
    /// </summary>
    public static WheelItem? At(double right, double down)
    {
        var distance = Math.Sqrt(right * right + down * down);
        if (distance < HubRadius)
            return null;
        var degrees = Degrees(right, down);
        var ring = distance < RingRadius ? RingRadius : Radius;
        return Slices.First(slice => slice.Outer == ring && slice.Holds(degrees)).Item;
    }

    /// <summary>The shape at a point <paramref name="right" /> of the wheel's centre and <paramref name="down" /> from it, however far out; null for none.</summary>
    public static WheelItem? ShapeAt(double right, double down) =>
        Math.Sqrt(right * right + down * down) < Radius ? null : Shapes.FirstOrDefault(slice => slice.Holds(Degrees(right, down)))?.Item;

    /// <summary>
    ///     Where the wheel's centre goes for the spot at (<paramref name="x" />, <paramref name="y" />) on a screen
    ///     <paramref name="width" /> by <paramref name="height" />: the place nearest the spot that has the wheel, the shapes and the line of
    ///     text below it, <paramref name="footer" /> high, on the screen and clear of <paramref name="keepOut" />; only on the
    ///     screen if no place is clear.
    /// </summary>
    public static (double X, double Y) Place(double x, double y, double footer, double width, double height, IReadOnlyList<ScreenBox> keepOut)
    {
        const double side = Radius + Margin;
        const double above = ShapeRadius + Margin;
        var before = ShapeRadius * Math.Sin((360 - Shapes[0].From) * Math.PI / 180) + Margin;
        var size = (Width: before + side, Height: above + side + footer);
        ScreenBox Box(double left, double top) => new ScreenBox(left, top, size.Width, size.Height).Inside(width, height);

        var wanted = Box(x - before, y - above);
        double[] lefts = [wanted.X, ..keepOut.SelectMany(box => new[] { box.X - size.Width, box.Right })];
        double[] tops = [wanted.Y, ..keepOut.SelectMany(box => new[] { box.Y - size.Height, box.Bottom })];
        var clear = from left in lefts
            from top in tops
            let box = Box(left, top)
            where !keepOut.Any(box.Overlaps)
            orderby Math.Pow(box.X - wanted.X, 2) + Math.Pow(box.Y - wanted.Y, 2)
            select box;
        var place = clear.DefaultIfEmpty(wanted).First();
        return (place.X + before, place.Y + above);
    }

    // The room kept round the wheel.
    private const double Margin = 8;

    // How far round one shape reaches.
    private const double ShapeSweep = 18;

    private static double Degrees(double right, double down) => (Math.Atan2(right, -down) * 180 / Math.PI + 360) % 360;

    private static IEnumerable<WheelSlice> ShapeSlices()
    {
        var shapes = (SquadShape[])Enum.GetValues(typeof(SquadShape));
        var position = Slices.First(slice => slice.Item.Order == SquadOrder.TakePosition);
        var from = position.From + (position.Sweep - shapes.Length * ShapeSweep) / 2;
        return shapes.Select((shape, i) => Slice(WheelItem.Of(shape), from + i * ShapeSweep, ShapeSweep, Radius, ShapeRadius, (Radius + ShapeRadius) / 2,
            from + (i + 0.5) * ShapeSweep));
    }

    private static WheelSlice Slice(WheelItem item, double from, double sweep, double inner, double outer, double labelRadius, double labelDegrees)
    {
        var angle = labelDegrees * Math.PI / 180;
        return new WheelSlice(item, from, sweep, inner, outer, labelRadius * Math.Sin(angle), -labelRadius * Math.Cos(angle));
    }
}

/// <summary>
///     The pointer over an open order wheel whose centre is at (<paramref name="centreX" />, <paramref name="centreY" />), first
///     seen at (<paramref name="startX" />, <paramref name="startY" />). A wheel placed off its spot opens with the pointer over
///     a slice or outside, so it picks nothing until it has moved and has been on the wheel. The shapes of a position are picked
///     beyond Take Position, going out from it or from one shape to another.
/// </summary>
public sealed class WheelPointer(double centreX, double centreY, double startX, double startY)
{
    /// <summary>How far the pointer moves before it picks.</summary>
    public const double Threshold = 10;

    private bool _moved;
    private bool _entered;
    private bool _onPosition;
    private bool _onShape;

    /// <summary>
    ///     The item the pointer at (<paramref name="x" />, <paramref name="y" />) is on, a shape only with
    ///     <paramref name="shapes" />; null for none, also for a pointer that was on a shape until it is back on the wheel.
    /// </summary>
    public WheelItem? At(double x, double y, bool shapes = false)
    {
        _moved |= Math.Pow(x - startX, 2) + Math.Pow(y - startY, 2) >= Threshold * Threshold;
        var onWheel = Math.Pow(x - centreX, 2) + Math.Pow(y - centreY, 2) <= OrderWheelLayout.Radius * OrderWheelLayout.Radius;
        _entered |= onWheel;
        if (_onShape && !shapes && !onWheel)
            return null;
        var item = _moved && _entered ? OrderWheelLayout.At(x - centreX, y - centreY) : null;
        if (shapes && _onPosition && OrderWheelLayout.ShapeAt(x - centreX, y - centreY) is { } shape)
            item = shape;
        _onPosition = item?.Order == SquadOrder.TakePosition;
        _onShape = item?.Shape != null;
        return item;
    }
}

/// <summary>
///     The turning of a position by dragging the pointer from (<paramref name="startX" />, <paramref name="startY" />) of the
///     screen: it faces the pointer once that has moved <see cref="WheelPointer.Threshold" />, and turns after it in steps of
///     at least <see cref="Step" />.
/// </summary>
public sealed class FacingDrag(double startX, double startY)
{
    /// <summary>How far round the pointer goes before the position turns after it, in degrees.</summary>
    public const double Step = 2;

    private bool _moved;

    /// <summary>
    ///     The way the position faces, right and up, once the pointer has been dragged; null to face as it does undragged. A
    ///     pointer close to the spot turns nothing.
    /// </summary>
    public (double Right, double Up)? Facing { get; private set; }

    /// <summary>
    ///     Follows the pointer to (<paramref name="x" />, <paramref name="y" />), the position being at (<paramref name="spotX" />,
    ///     <paramref name="spotY" />).
    /// </summary>
    public void Move(double x, double y, double spotX, double spotY)
    {
        _moved |= Math.Sqrt(Math.Pow(x - startX, 2) + Math.Pow(y - startY, 2)) >= WheelPointer.Threshold;
        var (right, up) = (x - spotX, spotY - y);
        if (_moved && Math.Sqrt(right * right + up * up) >= WheelPointer.Threshold && (Facing is not { } facing || Between(facing, (right, up)) >= Step))
            Facing = (right, up);
    }

    // The angle between two directions, in degrees.
    private static double Between((double Right, double Up) a, (double Right, double Up) b) =>
        Math.Abs(Math.Atan2(a.Right * b.Up - a.Up * b.Right, a.Right * b.Right + a.Up * b.Up)) * 180 / Math.PI;
}
