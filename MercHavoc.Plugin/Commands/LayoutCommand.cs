using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using Cinemachine;
using MercHavoc.Common.Commands;
using MercHavoc.Core.Maps;
using MercHavoc.Plugin.Contracts;
using MercHavoc.Plugin.Maps;
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Path = System.IO.Path;

namespace MercHavoc.Plugin.Commands;

/// <summary>Helps with writing map layouts: what a map scene has to place, and what a built map is like.</summary>
internal sealed class LayoutCommand : ICommand
{
    // How far from a place a path to it may end.
    private const float Reach = 12f;

    // Frames a picture's view is shown before it is taken, so what is culled by distance or not drawn yet appears.
    private const int ShotFrames = 12;

    private static Runner? _runner;

    public string Name => "layout";

    public string Usage => "pieces | unit <chassis> | reach | shot <name> [<x> <y> <half height>]";

    public string Description =>
        "Lists the pieces (with the size of their solid parts, as map-shells.json has them), lines and tiles of the loaded map scene, gives a chassis's size and parts for wrecks, as map-shells.json has them, checks on " +
        "each pathfinding grid that the places of the built map can be reached from its start, or saves a picture of the loaded " +
        "map, the whole of it unless a view is given, to the screenshots.";

    public string Execute(IReadOnlyList<string> args)
    {
        if (AstarPath.active == null)
            throw new CommandException("No map scene is loaded");
        switch (args.Count > 0 ? args[0].ToLowerInvariant() : "")
        {
            case "pieces":
                return Pieces();
            case "unit" when args.Count > 1:
                return Unit(string.Join(" ", args.Skip(1)));
            case "reach":
                return Reached(BuiltMap.Current ?? throw new CommandException("The loaded map isn't built from a layout"));
            case "shot" when args.Count is 2 or 5 && args[1].IndexOfAny(Path.GetInvalidFileNameChars()) < 0:
                return Shoot(args);
            default:
                throw new CommandException($"Usage: {Name} {Usage}");
        }
    }

    private static string Pieces()
    {
        var shell = new ShellPieces(SceneManager.GetActiveScene());
        return string.Join("\n", shell.PieceNames.OrderBy(n => n, StringComparer.Ordinal).Select(n => $"\"{n}\": {Size(shell.Find(n)!)},")
            .Concat(shell.LineNames.OrderBy(n => n, StringComparer.Ordinal).Select(n => $"line \"{n}\""))
            .Concat(shell.TileNames.OrderBy(n => n, StringComparer.Ordinal).Select(n => $"tile \"{n}\"")));
    }

    private static string Unit(string name)
    {
        var unit = UnitWrecks.Find(name);
        if (unit == null)
            throw new CommandException($"No chassis '{name}'");
        var size = UnitWrecks.Size(unit);
        return FormattableString.Invariant($"\"{name}\": {{ \"size\": [{size.x:0.#}, {size.y:0.#}], \"parts\": [{string.Join(", ", UnitWrecks.Parts(unit).Select(p => $"\"{p}\""))}] }}");
    }

    // The unturned size of a piece's solid parts around its centre.
    private static string Size(ShellPieces.Piece piece)
    {
        var source = piece.Source.transform;
        var back = Quaternion.Inverse(source.rotation);
        Vector2 size = Vector2.zero;
        foreach (var collider in source.GetComponentsInChildren<Collider2D>(true).Where(c => c.enabled && !c.isTrigger && !c.usedByComposite && c.gameObject.layer == 0))
        {
            var shapes = new PhysicsShapeGroup2D();
            collider.GetShapes(shapes);
            for (var i = 0; i < shapes.shapeCount; i++)
            {
                var points = new List<Vector2>();
                shapes.GetShapeVertices(i, points);
                foreach (var point in points.Select(p => back * (shapes.localToWorldMatrix.MultiplyPoint3x4(p) - source.position) - piece.Centre))
                    size = Vector2.Max(size, new Vector2(Mathf.Abs(point.x), Mathf.Abs(point.y)) * 2);
            }
        }

        return size == Vector2.zero ? "[]" : FormattableString.Invariant($"[{size.x:0.#}, {size.y:0.#}]");
    }

    private static string Reached(MapLayout layout)
    {
        var places = layout.Exits.Select(p => ("exit", p))
            .Concat(layout.Sectors.SelectMany(s => s.Spawn.Select(p => ($"{s.Name} spawn", p)).Concat(s.Defend.Select(p => ($"{s.Name} defend", p)))))
            .Concat(layout.Targets.SelectMany(t => t.Value.Select(p => (t.Key, p.At()))))
            .Concat(layout.Convoys.SelectMany(c => c).Select(p => ("convoy", p))).Concat(layout.Escort.Select(p => ("escort", p)))
            .Select(p => (Name: $"{p.Item1} ({p.Item2.X:0}, {p.Item2.Y:0})", At: OnMap(layout, p.Item2))).ToList();
        var start = OnMap(layout, layout.Spawns[0]);
        return string.Join("\n", AstarPath.active.data.graphs.Select((graph, g) =>
        {
            float longest = 0;
            var missed = new List<string>();
            foreach (var (name, at) in places)
            {
                var path = ABPath.Construct(start, at);
                path.nnConstraint.graphMask = GraphMask.FromGraphIndex((uint)g);
                AstarPath.StartPath(path);
                path.BlockUntilCalculated();
                if (path.CompleteState != PathCompleteState.Complete || Vector2.Distance(path.vectorPath[path.vectorPath.Count - 1], at) > Reach)
                    missed.Add(name);
                else
                    longest = Mathf.Max(longest, path.GetTotalLength() / Vector2.Distance(start, at));
            }

            return FormattableString.Invariant($"{graph.name}: {places.Count - missed.Count} of {places.Count} places, longest way {longest:0.00} of the straight line") +
                   (missed.Count == 0 ? "" : $"; not {string.Join(", ", missed)}");
        }));
    }

    private static Vector3 OnMap(MapLayout layout, System.Numerics.Vector2 p) =>
        TurnedMap.IsTurned ? new Vector3(layout.Width - p.X, layout.Height - p.Y) : new Vector3(p.X, p.Y);

    private static string Shoot(IReadOnlyList<string> args)
    {
        if (_runner == null)
        {
            var host = new GameObject("MercHavoc.LayoutCommand") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(host);
            _runner = host.AddComponent<Runner>();
        }

        var numbers = args.Skip(2).Select(a => float.Parse(a, CultureInfo.InvariantCulture)).ToList();
        var folder = Path.Combine(Paths.ConfigPath, "MercHavoc", "screenshots");
        Directory.CreateDirectory(folder);
        _runner.StartCoroutine(Shot(Path.Combine(folder, $"{args[1]}.png"), numbers.Count == 0 ? null : (new Vector2(numbers[0], numbers[1]), numbers[2])));
        return "Taking the picture";
    }

    private static IEnumerator Shot(string path, (Vector2 Centre, float HalfHeight)? view)
    {
        var camera = Camera.main!;
        var brain = camera.GetComponent<CinemachineBrain>();
        var hidden = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.enabled).ToList();
        // What is culled by distance is shown, and kept from culling itself until the picture is taken.
        var culled = Object.FindObjectsByType<DistanceDisabler>(FindObjectsSortMode.None).Where(d => d.enabled).ToList();
        culled.ForEach(d => d.enabled = false);
        var (position, size) = (camera.transform.position, camera.orthographicSize);
        if (view == null && MapBounds.Current is { } map)
            view = (new Vector2(map.Centre.X, map.Centre.Y), Mathf.Max(map.Max.Y - map.Min.Y, (map.Max.X - map.Min.X) / camera.aspect) / 2);
        if (brain != null)
            brain.enabled = false;
        hidden.ForEach(c => c.enabled = false);
        for (var i = 0; i < ShotFrames; i++)
        {
            if (view is var (centre, half))
            {
                camera.transform.position = new Vector3(centre.x, centre.y, position.z);
                camera.orthographicSize = half;
            }

            foreach (var distant in culled)
                distant.EnableObjects(true);
            yield return null;
        }

        ScreenCapture.CaptureScreenshot(path);
        yield return null;
        yield return null;
        foreach (var canvas in hidden.Where(c => c != null))
            canvas.enabled = true;
        foreach (var distant in culled.Where(d => d != null))
            distant.enabled = true;
        camera.transform.position = position;
        camera.orthographicSize = size;
        if (brain != null)
            brain.enabled = true;
    }

    private sealed class Runner : MonoBehaviour;
}
