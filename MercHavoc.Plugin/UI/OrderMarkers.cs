using System.Collections.Generic;
using System.Linq;
using MercHavoc.Allies;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Orders;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Squads;
using UnityEngine;

namespace MercHavoc.Plugin.UI;

/// <summary>Where the mission's world is on the reference screen of the HUD (<see cref="MenuStyle.Begin" />).</summary>
internal readonly struct HudView(Camera camera)
{
    private readonly float _scale = Screen.height / MenuStyle.ReferenceHeight;

    /// <summary>The point of the reference screen at <paramref name="world" />.</summary>
    public Vector2 Of(Vector2 world)
    {
        var screen = camera.WorldToScreenPoint(world);
        return new Vector2(screen.x / _scale, (Screen.height - screen.y) / _scale);
    }

    /// <summary><paramref name="distance" /> of the world on the reference screen.</summary>
    public float Length(float distance) => distance * MenuStyle.ReferenceHeight / (2 * camera.orthographicSize);
}

/// <summary>
///     The orders of the squad on the ground: per squadmate a diamond with its number where it goes or holds and a dashed line
///     to it from the unit, an arrow the way a position faces, brackets round what an order is about with the order's name, and,
///     when asked, brackets round whom orders go to.
/// </summary>
internal sealed class OrderMarkers
{
    private const float Stroke = 2f;
    private const float Shadow = 4f;
    private const float Thin = 1f;
    private const float Radius = 9f;
    private const float Dash = 8f;
    private const float Gap = 6f;
    private const float Arm = 10f;
    private const float BracketRoom = 6f;
    private const float ArrowStart = 16f;
    private const float ArrowEnd = 48f;
    private const float ArrowHead = 12f;
    private const float LineHeight = 20f;
    private const float LabelWidth = 160f;

    private static readonly Color Route = new(1f, 1f, 1f, 0.75f);

    private readonly List<(Rect Rect, string Text, Color Color)> _labels = [];
    private readonly List<IOrderTarget> _targets = [];
    private readonly List<UnitOrder> _positions = [];
    private readonly Dictionary<int, string> _numbers = new();

    /// <summary>Draws the markers on the repaint pass, those round whom orders go to if <paramref name="addressed" />.</summary>
    public void Draw(MenuStyle style, HudView view, bool addressed)
    {
        _labels.Clear();
        _targets.Clear();
        _positions.Clear();
        using (var shapes = HudShapes.Begin())
        {
            foreach (var (unitId, ally) in SquadDeployment.Deployed)
                if (!ally.IsDestroyed && !ally.IsStoodDown)
                    Order(shapes, view, unitId, ally);
            if (addressed)
                Addressed(shapes, view);
        }

        foreach (var (rect, text, color) in _labels)
            HudPaint.Text(rect, text, style.HudButton, color);
    }

    private void Order(HudShapes.Batch shapes, HudView view, int unitId, AiVehicle ally)
    {
        var order = ally.Given;
        if (Place(ally) is { } place)
        {
            var (at, goal) = (view.Of(ally.Position), view.Of(place));
            var room = view.Length(ally.Reach);
            var way = goal - at;
            if (way.magnitude > room + Radius)
                shapes.Dashes(at + way.normalized * room, goal - way.normalized * Radius, Dash, Gap, Thin, Route);
            shapes.Diamond(goal, Radius, Shadow, HudPaint.Outline);
            shapes.Diamond(goal, Radius, Stroke, Color.white);
            _labels.Add((new Rect(goal.x + Radius - 4, goal.y - Radius - LineHeight + 4, 28, LineHeight), Number(unitId), Color.white));
        }

        if (order is { Point: { } point, Facing: { } facing } && !_positions.Contains(order))
        {
            _positions.Add(order);
            var middle = view.Of(new Vector2(point.X, point.Y));
            var ahead = new Vector2(facing.X, -facing.Y);
            shapes.Arrow(middle + ahead * ArrowStart, middle + ahead * ArrowEnd, ArrowHead, Stroke, Color.white);
        }

        if (order.Target is not OrderTarget { Exists: true } target || _targets.Contains(target))
            return;
        _targets.Add(target);
        var color = order.Kind == OrderKind.Guard ? Color.white : MenuStyle.ErrorColor;
        var centre = view.Of(new Vector2(target.Position.X, target.Position.Y));
        var half = view.Length(target.Reach) + BracketRoom;
        shapes.Brackets(centre, half, Arm, Stroke, color);
        _labels.Add((new Rect(centre.x - LabelWidth / 2, centre.y - half - LineHeight - 2, LabelWidth, LineHeight), OrderReadout.Name(OrderTerms.Of(order.Kind)), color));
    }

    private static void Addressed(HudShapes.Batch shapes, HudView view)
    {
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

    private static void Bracket(HudShapes.Batch shapes, HudView view, AiVehicle unit) =>
        shapes.Brackets(view.Of(unit.Position), view.Length(unit.Reach) + BracketRoom, Arm, Stroke, MenuStyle.AccentColor);

    // Where the unit drives to, or the point it holds; null for one that stands with nowhere to go.
    private static Vector2? Place(AiVehicle unit) => unit.Goal ?? (unit.Order == AiOrder.Hold ? unit.HoldPosition : null);

    private string Number(int unitId)
    {
        if (!_numbers.TryGetValue(unitId, out var number))
            _numbers[unitId] = number = unitId.ToString();
        return number;
    }
}
