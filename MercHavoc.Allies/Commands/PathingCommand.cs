using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MercHavoc.Common.Commands;
using Pathfinding;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MercHavoc.Allies.Commands;

/// <summary>
///     Shows the scene's A* graphs, the path settings of the units that path on them and the AI vehicles' sizes and
///     positions, for checking what a vehicle paths on against the room it needs, and runs the pathing bench
///     (<see cref="PathBench" />).
/// </summary>
internal sealed class PathingCommand : ICommand
{
    public string Name => "pathing";

    public string Usage => $"graphs | agents | vehicles | obstacles | bench {PathBench.Usage}";

    public string Description =>
        "Shows the scene's A* graphs (kind, size, node size, collision, erosion, tags), the graph mask, tags and radius of the units " +
        "that path on them, the AI vehicles' hull sizes and nearest nodes, or the solid colliders on the grid's collision layers by layer and name; " +
        "bench measures how AI vehicles get stuck driving between points, along a route or an escort path, following the driven player, or placed at a wall.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (AstarPath.active == null)
            throw new CommandException("No A* graphs in this scene");
        return (args.Count > 0 ? args[0].ToLowerInvariant() : "graphs") switch
        {
            "graphs" => Graphs(),
            "agents" => Agents(),
            "vehicles" => Vehicles(),
            "obstacles" => Obstacles(),
            "bench" => PathBench.Command(args.Skip(1).ToList()),
            _ => throw new CommandException($"Usage: {Name} {Usage}")
        };
    }

    // The solid colliders on the first grid's collision layers, per layer: how many, how many of them small, and examples.
    private static string Obstacles()
    {
        var grid = AstarPath.active.graphs.OfType<GridGraph>().FirstOrDefault() ?? throw new CommandException("No grid graph");
        var mask = grid.collision.mask.value;
        var colliders = Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None)
            .Where(c => c.enabled && !c.isTrigger && (mask & (1 << c.gameObject.layer)) != 0)
            .ToList();
        return string.Join("\n", colliders.GroupBy(c => c.gameObject.layer).OrderBy(g => g.Key).Select(layer =>
        {
            var small = layer.Where(c => Mathf.Max(c.bounds.size.x, c.bounds.size.y) < 4f).ToList();
            var examples = small.GroupBy(ObjectName).OrderByDescending(g => g.Count()).Take(10).Select(g => $"{g.Key} x{g.Count()}");
            var large = layer.Except(small).GroupBy(ObjectName).OrderByDescending(g => g.Count()).Take(10).Select(g => $"{g.Key} x{g.Count()}");
            return $"layer {layer.Key} ({LayerMask.LayerToName(layer.Key)}): {layer.Count()} colliders, {small.Count} under 4 across " +
                   $"(e.g. {string.Join(", ", examples)}); larger e.g. {string.Join(", ", large)}";
        }));
    }

    // An obstacle's object name under its parent's, without numbering.
    private static string ObjectName(Component component)
    {
        var parent = component.transform.parent;
        return Regex.Replace((parent == null ? "" : parent.name + "/") + component.name, @"[\s\d()]+(?=/|$)", "");
    }

    private static string Graphs()
    {
        var tags = AstarPath.active.GetTagNames();
        var lines = new List<string> { $"tags: {string.Join(", ", tags.Select((t, i) => $"{i}={t}"))}" };
        var graphs = AstarPath.active.graphs;
        for (var i = 0; i < graphs.Length; i++)
            lines.Add($"[{i}] {Describe(graphs[i])}");
        return string.Join("\n", lines);
    }

    private static string Describe(NavGraph? graph)
    {
        switch (graph)
        {
            case null:
                return "none";
            case GridGraph grid:
            {
                var c = grid.collision;
                var nodes = grid.nodes ?? [];
                var walkable = nodes.Where(n => n != null && n.Walkable).ToList();
                var tagCounts = string.Join(" ", walkable.GroupBy(n => n.Tag).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"));
                var rules = string.Join(", ", grid.rules.GetRules().Select(r => r.GetType().Name));
                return $"{grid.GetType().Name} '{grid.name}': {grid.width}x{grid.depth} nodes of {grid.nodeSize:0.##}, center {grid.center}, " +
                       $"rotation {grid.rotation}, neighbours {grid.neighbours}, cut corners {grid.cutCorners}; collision {c.collisionCheck} " +
                       $"{c.type} diameter {c.diameter:0.##} mask {c.mask.value} use2D {c.use2D}; erosion {grid.erodeIterations} " +
                       $"tags {grid.erosionUseTags} first {grid.erosionFirstTag}; rules [{rules}]; walkable {walkable.Count}/{nodes.Length}, " +
                       $"walkable by tag {tagCounts}";
            }
            case RecastGraph recast:
                return $"RecastGraph '{recast.name}': cell {recast.cellSize:0.##}, character radius {recast.characterRadius:0.##}, " +
                       $"tiles {recast.tileXCount}x{recast.tileZCount}";
            default:
            {
                var count = 0;
                graph.GetNodes(_ => count++);
                return $"{graph.GetType().Name} '{graph.name}': {count} nodes";
            }
        }
    }

    // The units that path: a Seeker's graph mask and tags, and the radius of their movement script.
    private static string Agents()
    {
        var lines = new List<string>();
        foreach (var group in Object.FindObjectsByType<Seeker>(FindObjectsSortMode.None).GroupBy(Key))
            lines.Add($"{group.Count()}x {group.Key}");
        foreach (var group in Object.FindObjectsByType<FollowerEntity>(FindObjectsSortMode.None).GroupBy(Key))
            lines.Add($"{group.Count()}x {group.Key}");
        return lines.Count == 0 ? "No pathing units in the scene" : string.Join("\n", lines);
    }

    private static string Key(Seeker seeker)
    {
        var ai = seeker.GetComponent<IAstarAI>();
        var mover = ai == null ? "no mover" : $"{ai.GetType().Name} radius {ai.radius:0.##}";
        return $"{Root(seeker)} Seeker mask {seeker.graphMask} tags {seeker.traversableTags:X}, {mover}, size {Size(seeker)}";
    }

    private static string Key(FollowerEntity follower)
    {
        var settings = follower.pathfindingSettings;
        return $"{Root(follower)} FollowerEntity mask {settings.graphMask} tags {settings.traversableTags:X} radius {follower.radius:0.##}, size {Size(follower)}";
    }

    private static string Root(Component component) => component.transform.root.name.Replace("(Clone)", "").Trim();

    // The extent of a unit's colliders on the unit layers, as width x height.
    private static string Size(Component component)
    {
        var colliders = component.transform.root.GetComponentsInChildren<Collider2D>()
            .Where(c => c.enabled && !c.isTrigger)
            .ToList();
        if (colliders.Count == 0)
            return "no solid colliders";
        var bounds = colliders[0].bounds;
        foreach (var collider in colliders.Skip(1))
            bounds.Encapsulate(collider.bounds);
        return $"{bounds.size.x:0.#}x{bounds.size.y:0.#}";
    }

    // The nearest walkable node to a point on the graphs of a mask, with its area: nodes of one area connect.
    private static string Node(Vector2 point, GraphMask mask)
    {
        var constraint = NearestNodeConstraint.Walkable;
        constraint.graphMask = mask;
        var nearest = AstarPath.active.GetNearest(point, constraint);
        return nearest.node == null
            ? "none"
            : $"graph {nearest.node.GraphIndex} tag {nearest.node.Tag} area {nearest.node.Area} at {((Vector2)nearest.position).x:0.#},{((Vector2)nearest.position).y:0.#}";
    }

    private static string Vehicles()
    {
        if (AiVehicles.All.Count == 0)
            return "No AI vehicles";
        return string.Join("\n", AiVehicles.All.Select(vehicle =>
        {
            var node = Node(vehicle.Position, vehicle.Navigation.Mask);
            var leader = vehicle.Leader == null ? "no leader" : $"leader's {Node(vehicle.Leader.position, vehicle.Navigation.Mask)}";
            return $"[{vehicle.Index}] {vehicle.name}: size {Size(vehicle)}, pos {vehicle.Position.x:0.#},{vehicle.Position.y:0.#}, " +
                   $"{vehicle.Navigation.Describe()}, nearest walkable node {node}, {leader}";
        }));
    }
}
