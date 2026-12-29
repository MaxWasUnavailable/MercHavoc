using System.Collections.Generic;
using MercHavoc.Allies;
using MercHavoc.Common.Gui;
using MercHavoc.Common.Orders;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Squads;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Squads;
using UnityEngine;
using Numerics = System.Numerics;

namespace MercHavoc.Plugin.UI;

/// <summary>
///     The order markers on the tac map: each squadmate is a white dot with its number, and the way to its place is a dashed
///     line along the path it drives. A place its unit has as good as reached has no diamond. The enemies the squad knows of
///     (<see cref="TacMapEnemies" />) are red dots under them, dimmer while out of sight, but for those with an objective's mark.
/// </summary>
internal sealed class MapMarkers() : OrderMarkers(new MarkerSizes(6f, 9f, 28f, 9f, 6f))
{
    private const float Dot = 5f;
    private const float DotEdge = 1.5f;
    private const float NumberWidth = 12f;
    private const float NumberHeight = 16f;
    private const float Dash = 6f;
    private const float Gap = 5f;
    private const float DashWidth = 1.5f;
    private const float DashEdge = 3.5f;
    private const float EnemyDot = 3.5f;
    private const float EnemyEdge = 1.5f;

    // The red of an objective to attack, and what is left of it for an enemy out of sight.
    private static readonly Color EnemyRed = ObjectiveMarks.Color(ObjectiveTask.Attack, true);
    private static readonly Color SeenRed = new(EnemyRed.r, EnemyRed.g, EnemyRed.b, 0.5f);
    private static readonly Color SeenOutline = new(0f, 0f, 0f, 0.4f);

    private readonly UnitRoutes _routes = new();
    private readonly List<ScreenBox> _taken = [];
    private readonly List<Numerics.Vector2> _way = [];
    private readonly List<(Numerics.Vector2 From, Numerics.Vector2 To)> _dashes = [];

    /// <summary>What of the HUD is drawn over the map, which the markers leave free; null for nothing.</summary>
    public Rect? Covered { get; set; }

    /// <inheritdoc />
    protected override Rect? Hidden => Covered;

    /// <summary>Draws the markers on the <paramref name="map" /> (<see cref="OrderMarkers.Draw" />).</summary>
    public void Draw(MenuStyle style, MapView map, OpenWheel? wheel)
    {
        _taken.Clear();
        _routes.Read();
        base.Draw(style, map, wheel);
    }

    /// <inheritdoc />
    protected override void Units(HudShapes.Batch shapes, IOrderView view)
    {
        Enemies(shapes, view, MapEnemyKind.LastSeen, SeenRed, SeenOutline);
        Enemies(shapes, view, MapEnemyKind.InSight, EnemyRed, HudPaint.Outline);
        foreach (var (_, ally) in SquadDeployment.Deployed)
            if (Listens(ally))
            {
                var at = view.Of(ally.Position);
                _taken.Add(new ScreenBox(at.x - Dot, at.y - Dot, 2 * Dot, 2 * Dot));
            }

        foreach (var (unitId, ally) in SquadDeployment.Deployed)
            if (Listens(ally))
            {
                var at = view.Of(ally.Position);
                shapes.Disc(at, Dot + DotEdge, HudPaint.Outline);
                shapes.Disc(at, Dot, Color.white);
                Label(unitId, at);
            }
    }

    private static void Enemies(HudShapes.Batch shapes, IOrderView view, MapEnemyKind kind, Color color, Color outline)
    {
        foreach (var (enemy, shown) in TacMapEnemies.Read())
            if (shown == kind && enemy.Exists)
            {
                var at = view.Of(new Vector2(enemy.KnownAt.X, enemy.KnownAt.Y));
                shapes.Disc(at, EnemyDot + EnemyEdge, outline);
                shapes.Disc(at, EnemyDot, color);
            }
    }

    /// <summary>
    ///     Draws the path the unit drives, on from its end to the place; for a place it hasn't been given yet, straight to it.
    /// </summary>
    protected override void Way(HudShapes.Batch shapes, IOrderView view, int unitId, AiVehicle ally, Vector2 place, UnitOrder order)
    {
        _way.Clear();
        _way.Add(Screen(view, ally.Position));
        // Its ends move between two readings.
        if (order == ally.Given && _routes.Of(unitId) is { } route)
            for (var i = 1; i < route.Count - 1; i++)
                _way.Add(Screen(view, new Vector2(route[i].X, route[i].Y)));
        _way.Add(Screen(view, place));

        _dashes.Clear();
        RouteLine.Dashes(_way, Dash, Gap, Dot, Sizes.Radius, _dashes);
        foreach (var (from, to) in _dashes)
            shapes.Line(new Vector2(from.X, from.Y), new Vector2(to.X, to.Y), DashEdge, HudPaint.Outline);
        foreach (var (from, to) in _dashes)
            shapes.Line(new Vector2(from.X, from.Y), new Vector2(to.X, to.Y), DashWidth, Color.white);
    }

    /// <inheritdoc />
    protected override Rect NumberAt(Vector2 mark)
    {
        var box = MarkLabels.Place(mark.x, mark.y, Sizes.Radius, NumberWidth, NumberHeight, _taken);
        _taken.Add(box);
        return new Rect((float)box.X, (float)box.Y, (float)box.Width, (float)box.Height);
    }

    /// <inheritdoc />
    protected override bool ShowsGoal(Vector2 at, Vector2 goal) => (goal - at).magnitude > 2 * Sizes.Radius;

    private static Numerics.Vector2 Screen(IOrderView view, Vector2 world)
    {
        var point = view.Of(world);
        return new Numerics.Vector2(point.x, point.y);
    }
}

/// <summary>The ways the squadmates have to their places (<see cref="AiRoute" />) as lines, read ten times a second.</summary>
internal sealed class UnitRoutes
{
    private const float ReadSeconds = 0.1f;

    // How far a line may cut the corners of a path, in the world.
    private const float Tolerance = 2.5f;

    private readonly Dictionary<int, (AiVehicle Ally, AiRoute Route, List<Numerics.Vector2> Way)> _routes = new();
    private float _read = float.MinValue;

    /// <summary>Reads the ways if it is time to.</summary>
    public void Read()
    {
        if (Time.unscaledTime < _read + ReadSeconds)
            return;
        _read = Time.unscaledTime;
        foreach (var (unitId, ally) in SquadDeployment.Deployed)
        {
            if (!_routes.TryGetValue(unitId, out var known) || known.Ally != ally)
                _routes[unitId] = known = (ally, new AiRoute(ally), []);
            known.Way.Clear();
            if (ally.IsDestroyed || OrderMarkers.Place(ally) is not { } place)
                continue;
            known.Route.Read(place, known.Way);
            RouteLine.Simplify(known.Way, Tolerance);
        }
    }

    /// <summary>The way of the unit <paramref name="unitId" />, from where it was to where its place was as it was read; null for a unit without one.</summary>
    public IReadOnlyList<Numerics.Vector2>? Of(int unitId) => _routes.TryGetValue(unitId, out var known) ? known.Way : null;
}
