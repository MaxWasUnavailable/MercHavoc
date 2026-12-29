using System.Collections.Generic;
using MercHavoc.Allies;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Orders;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Squads;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>How large order markers are, on the reference screen.</summary>
/// <param name="Radius">From the middle of a place's diamond to its corners.</param>
/// <param name="ArrowStart">From a place to the start of its arrow.</param>
/// <param name="ArrowEnd">From a place to the end of its arrow.</param>
/// <param name="ArrowHead">The length of an arrow's head.</param>
/// <param name="Arm">The length of a bracket's arms.</param>
internal readonly record struct MarkerSizes(float Radius, float ArrowStart, float ArrowEnd, float ArrowHead, float Arm);

/// <summary>
///     The orders of the squad: per squadmate a diamond with its number where it goes or holds and the way to it from the unit,
///     a bar joining the places of a position and an arrow the way it faces, and brackets round what an order is about with the
///     order's name. <see cref="GroundMarkers" /> has them on the ground, <see cref="MapMarkers" /> on the tac map.
/// </summary>
internal abstract class OrderMarkers(MarkerSizes sizes)
{
    protected const float Stroke = 2f;
    protected const float Shadow = 4f;
    protected const float Thin = 1f;
    protected const float LineHeight = 20f;
    protected const float BracketRoom = 6f;
    private const float Dash = 8f;
    private const float Gap = 6f;
    private const float LabelWidth = 160f;

    private static readonly Color Route = new(1f, 1f, 1f, 0.75f);
    private static readonly Color Bar = new(1f, 1f, 1f, 0.6f);

    private readonly List<(Rect Rect, string Text, Color Color)> _labels = [];
    private readonly List<IOrderTarget> _targets = [];
    private readonly Dictionary<UnitOrder, List<Vector2>> _positions = new();
    private readonly Dictionary<int, string> _numbers = new();

    /// <summary>How large the markers are.</summary>
    protected MarkerSizes Sizes => sizes;

    /// <summary>
    ///     Draws the markers on the repaint pass, with the places of the position being turned on the <paramref name="wheel" /> in
    ///     place of those its units have.
    /// </summary>
    protected void Draw(MenuStyle style, IOrderView view, OpenWheel? wheel)
    {
        _labels.Clear();
        _targets.Clear();
        _positions.Clear();
        using (var shapes = HudShapes.Begin(Hidden))
        {
            Units(shapes, view);
            foreach (var (unitId, ally) in SquadDeployment.Deployed)
                if (Listens(ally))
                    if (Turned(wheel, unitId) is { } place)
                        Goal(shapes, view, unitId, ally, place, wheel!.Position!);
                    else
                        Order(shapes, view, unitId, ally);
            foreach (var position in _positions)
                Position(shapes, view, position.Key, position.Value);
        }

        foreach (var (rect, text, color) in _labels)
            if (Hidden is not { } hidden || !hidden.Overlaps(rect))
                HudPaint.Text(rect, text, style.HudButton, color);
    }

    /// <summary>A part of the reference screen the markers leave free; null for none.</summary>
    protected virtual Rect? Hidden => null;

    /// <summary>True for a squadmate that carries out orders.</summary>
    protected static bool Listens(AiVehicle ally) => !ally.IsDestroyed && !ally.IsStoodDown;

    /// <summary>Draws what marks the units themselves.</summary>
    protected abstract void Units(HudShapes.Batch shapes, IOrderView view);

    /// <summary>
    ///     Draws the way of the unit <paramref name="unitId" /> to its <paramref name="place" />, where it stands on
    ///     <paramref name="order" />.
    /// </summary>
    protected abstract void Way(HudShapes.Batch shapes, IOrderView view, int unitId, AiVehicle ally, Vector2 place, UnitOrder order);

    /// <summary>Where the number of the mark at <paramref name="mark" /> goes.</summary>
    protected abstract Rect NumberAt(Vector2 mark);

    /// <summary>True if a place at <paramref name="goal" /> is marked, its unit being at <paramref name="at" />.</summary>
    protected virtual bool ShowsGoal(Vector2 at, Vector2 goal) => true;

    /// <summary>Has the number of the unit <paramref name="unitId" /> drawn by the mark at <paramref name="mark" />.</summary>
    protected void Label(int unitId, Vector2 mark) => _labels.Add((NumberAt(mark), Number(unitId), Color.white));

    /// <summary>Draws a stretch of a way straight from <paramref name="from" /> to <paramref name="to" />.</summary>
    protected static void Dashes(HudShapes.Batch shapes, Vector2 from, Vector2 to) => shapes.Dashes(from, to, Dash, Gap, Thin, Route);

    private void Order(HudShapes.Batch shapes, IOrderView view, int unitId, AiVehicle ally)
    {
        var order = ally.Given;
        if (Place(ally) is { } place)
            Goal(shapes, view, unitId, ally, place, order);

        if (order.Target is not OrderTarget { Exists: true } target || _targets.Contains(target))
            return;
        _targets.Add(target);
        var color = order.Kind == OrderKind.Guard ? Color.white : MenuStyle.ErrorColor;
        var centre = view.Of(ally.MarkedAt ?? new Vector2(target.Position.X, target.Position.Y));
        var half = view.Length(target.Reach) + BracketRoom;
        shapes.Brackets(centre, half, sizes.Arm, Stroke, color);
        _labels.Add((new Rect(centre.x - LabelWidth / 2, centre.y - half - LineHeight - 2, LabelWidth, LineHeight), OrderReadout.Name(OrderTerms.Of(order.Kind)), color));
    }

    // Where a unit goes or holds, and its way there; the place in a position is kept for the bar. The place of a unit that
    // flanks has an arrow to the enemy.
    private void Goal(HudShapes.Batch shapes, IOrderView view, int unitId, AiVehicle ally, Vector2 place, UnitOrder order)
    {
        var goal = view.Of(place);
        Way(shapes, view, unitId, ally, place, order);
        if (order.Kind == OrderKind.Flank && ally is { AttackPlace: not null, MarkedAt: { } enemy })
            Arrow(shapes, goal, (view.Of(enemy) - goal).normalized);
        if (ShowsGoal(view.Of(ally.Position), goal))
        {
            shapes.Diamond(goal, sizes.Radius, Shadow, HudPaint.Outline);
            shapes.Diamond(goal, sizes.Radius, Stroke, Color.white);
            Label(unitId, goal);
        }

        if (order.Kind != OrderKind.TakePosition)
            return;
        if (!_positions.TryGetValue(order, out var places))
            _positions[order] = places = [];
        places.Add(place);
    }

    // The bar joins a column's places from front to back, those of any other shape from side to side.
    private void Position(HudShapes.Batch shapes, IOrderView view, UnitOrder order, List<Vector2> places)
    {
        var facing = new Vector2(order.Facing!.Value.X, order.Facing.Value.Y);
        var along = order.Shape == PositionShape.Column ? facing : Vector2.Perpendicular(facing);
        places.Sort((a, b) => Vector2.Dot(a, along).CompareTo(Vector2.Dot(b, along)));
        for (var i = 1; i < places.Count; i++)
        {
            var (from, to) = (view.Of(places[i - 1]), view.Of(places[i]));
            var way = (to - from).normalized;
            if ((to - from).magnitude > 2 * sizes.Radius)
                shapes.Line(from + way * sizes.Radius, to - way * sizes.Radius, Thin, Bar);
        }

        Arrow(shapes, view.Of(new Vector2(order.Point!.Value.X, order.Point.Value.Y)), new Vector2(facing.x, -facing.y));
    }

    private void Arrow(HudShapes.Batch shapes, Vector2 from, Vector2 way) =>
        shapes.Arrow(from + way * sizes.ArrowStart, from + way * sizes.ArrowEnd, sizes.ArrowHead, Stroke, Color.white);

    // The place of the unit in the position being turned; null for one it isn't for.
    private static Vector2? Turned(OpenWheel? wheel, int unitId)
    {
        if (wheel is { Turning: true })
            foreach (var (id, place) in wheel.Places)
                if (id == unitId)
                    return place;
        return null;
    }

    /// <summary>
    ///     The place of <paramref name="unit" /> in a position, by its ward or round the enemy it was told to attack, else where it
    ///     drives to or the point it holds; null for one that stands with nowhere to go.
    /// </summary>
    public static Vector2? Place(AiVehicle unit) => unit.Given.Kind is OrderKind.TakePosition or OrderKind.Guard ? unit.HoldPosition : unit.AttackPlace ?? unit.Goal ?? (unit.Order == AiOrder.Hold ? unit.HoldPosition : null);

    private string Number(int unitId)
    {
        if (!_numbers.TryGetValue(unitId, out var number))
            _numbers[unitId] = number = unitId.ToString();
        return number;
    }
}

/// <summary>
///     The order markers on the ground: the way to a unit's place is a dashed line from the unit, by the point it drives at on
///     the way to flank, and, when asked, brackets show round whom orders go to.
/// </summary>
internal sealed class GroundMarkers() : OrderMarkers(new MarkerSizes(9f, 16f, 48f, 12f, 10f))
{
    private bool _addressed;

    /// <summary>
    ///     Draws the markers (<see cref="OrderMarkers.Draw" />), and those round whom orders go to if <paramref name="addressed" />.
    /// </summary>
    public void Draw(MenuStyle style, IOrderView view, bool addressed, OpenWheel? wheel)
    {
        _addressed = addressed;
        Draw(style, view, wheel);
    }

    /// <inheritdoc />
    protected override void Units(HudShapes.Batch shapes, IOrderView view)
    {
        if (!_addressed)
            return;
        var addressed = SquadOrders.Addressed;
        if (addressed.IsEscort)
        {
            foreach (var group in EscortGroup.All)
                foreach (var unit in group.Units)
                    if (!group.StoodDown && !unit.Home && !unit.Lost)
                        Bracket(shapes, view, unit.Vehicle);
            return;
        }

        foreach (var (_, ally) in SquadOrders.Squadmates(addressed))
            Bracket(shapes, view, ally);
    }

    /// <inheritdoc />
    protected override void Way(HudShapes.Batch shapes, IOrderView view, int unitId, AiVehicle ally, Vector2 place, UnitOrder order)
    {
        var (at, goal) = (view.Of(ally.Position), view.Of(place));
        var room = view.Length(ally.Reach);
        if (order.Kind == OrderKind.Flank && ally is { AttackPlace: { } flank, Goal: { } next } && next != flank)
        {
            var by = view.Of(next);
            if ((by - at).magnitude > room)
                Dashes(shapes, at + (by - at).normalized * room, by);
            (at, room) = (by, 0f);
        }

        var way = goal - at;
        if (way.magnitude > room + Sizes.Radius)
            Dashes(shapes, at + way.normalized * room, goal - way.normalized * Sizes.Radius);
    }

    /// <inheritdoc />
    protected override Rect NumberAt(Vector2 mark) => new(mark.x + Sizes.Radius - 4, mark.y - Sizes.Radius - LineHeight + 4, 28, LineHeight);

    private void Bracket(HudShapes.Batch shapes, IOrderView view, AiVehicle unit) =>
        shapes.Brackets(view.Of(unit.Position), view.Length(unit.Reach) + BracketRoom, Sizes.Arm, Stroke, MenuStyle.AccentColor);
}
