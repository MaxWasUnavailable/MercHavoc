using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Worlds;

/// <summary>An area enclosed by the strategic map's outlines.</summary>
/// <param name="Corners">Its corners, counterclockwise.</param>
public sealed record OutlinedArea(IReadOnlyList<MapPoint> Corners)
{
    /// <summary>Its size, in square map units; what lies inside it, such as an island, isn't taken off.</summary>
    public double Size { get; } = SignedSize(Corners);

    /// <summary>True when <paramref name="point" /> lies inside its corners.</summary>
    public bool Contains(MapPoint point)
    {
        var inside = false;
        for (int i = 0, j = Corners.Count - 1; i < Corners.Count; j = i++)
        {
            var (a, b) = (Corners[i], Corners[j]);
            if (a.Y > point.Y != b.Y > point.Y && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }

        return inside;
    }

    /// <summary>Triangles that cover it, three indices into <see cref="Corners" /> each, one triangle after the other.</summary>
    public IReadOnlyList<int> Triangles()
    {
        var triangles = new List<int>();
        var left = Enumerable.Range(0, Corners.Count).ToList();
        while (left.Count > 2)
        {
            var at = Enumerable.Range(0, left.Count).Cast<int?>().FirstOrDefault(i => IsEar(left, i!.Value));
            if (at is not { } ear)
                break;
            var (a, b, c) = Around(left, ear);
            if (Turn(Corners[a], Corners[b], Corners[c]) > Flat)
                triangles.AddRange([a, b, c]);
            left.RemoveAt(ear);
        }

        return triangles;
    }

    internal static double SignedSize(IReadOnlyList<MapPoint> corners) =>
        corners.Select((a, i) => (A: a, B: corners[(i + 1) % corners.Count])).Sum(e => e.A.X * e.B.Y - e.A.Y * e.B.X) / 2;

    // Twice the size of a triangle below which its corners lie on one line.
    private const double Flat = 1e-6;

    // A corner that can be cut off: one on a straight edge, or one that turns inwards with no other corner in its triangle.
    private bool IsEar(IReadOnlyList<int> left, int i)
    {
        var (a, b, c) = Around(left, i);
        var (p, q, r) = (Corners[a], Corners[b], Corners[c]);
        var turn = Turn(p, q, r);
        if (Math.Abs(turn) <= Flat)
            return true;
        return turn > 0 && left.Select(k => Corners[k]).Where(o => o != p && o != q && o != r)
            .All(o => Turn(p, q, o) < 0 || Turn(q, r, o) < 0 || Turn(r, p, o) < 0);
    }

    private static (int Before, int At, int After) Around(IReadOnlyList<int> left, int i) =>
        (left[(i + left.Count - 1) % left.Count], left[i], left[(i + 1) % left.Count]);

    private static double Turn(MapPoint a, MapPoint b, MapPoint c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
}

/// <summary>
///     The areas enclosed by lines drawn on the strategic map and by the map's frame. The lines don't have to meet exactly:
///     an end that stops short of the frame or of another line is drawn on to it.
/// </summary>
public sealed class MapAreas
{
    /// <summary>How far a line's end may stop short of another line.</summary>
    public const double Reach = 7;

    /// <summary>How far a line's end may stop short of the frame.</summary>
    public const double FrameReach = 12;

    // Slivers where two lines run beside each other are no areas.
    private const double SmallestSize = 150;

    // Points closer than this are the same one.
    private const double Same = 0.05;

    private MapAreas(IReadOnlyList<OutlinedArea> areas) => All = areas;

    /// <summary>The areas, the smallest first. The open sea, the largest that the frame and the lines leave, is none.</summary>
    public IReadOnlyList<OutlinedArea> All { get; }

    /// <summary>The smallest area around <paramref name="point" />, so an island rather than the lake it lies in; null for a point in none.</summary>
    public OutlinedArea? At(MapPoint point) => All.FirstOrDefault(a => a.Contains(point));

    /// <summary>
    ///     The areas between <paramref name="lines" />, each the corners of a line in order, on a map from (0, 0) to
    ///     <paramref name="corner" />.
    /// </summary>
    public static MapAreas Find(IEnumerable<IReadOnlyList<MapPoint>> lines, MapPoint corner)
    {
        var drawn = lines.Where(l => l.Count > 1).Select(l => l.ToList()).ToList();
        if (drawn.Count == 0)
            return new MapAreas([]);

        foreach (var line in drawn.Where(l => l[0].DistanceTo(l[l.Count - 1]) > Same))
        {
            line[0] = Joined(line[0], line, drawn, corner);
            line[line.Count - 1] = Joined(line[line.Count - 1], line, drawn, corner);
        }

        drawn.Add([new MapPoint(0, 0), new MapPoint(corner.X, 0), corner, new MapPoint(0, corner.Y), new MapPoint(0, 0)]);
        var areas = Faces(Joints(drawn)).Select(corners => new OutlinedArea(corners)).Where(a => a.Size >= SmallestSize).OrderBy(a => a.Size).ToList();
        // The largest is the open sea.
        return new MapAreas(areas.Take(areas.Count - 1).ToList());
    }

    // The end of a line, moved onto another line's nearest corner or edge and onto the frame, where it stops just short of them.
    private static MapPoint Joined(MapPoint end, List<MapPoint> line, List<List<MapPoint>> lines, MapPoint corner)
    {
        var others = lines.Where(l => l != line).ToList();
        var near = others.SelectMany(Edges).Select(e => Nearest(end, e.From, e.To)).OrderBy(end.DistanceTo).Cast<MapPoint?>().FirstOrDefault();
        if (near is not { } joint || end.DistanceTo(joint) > Reach)
            return OnFrame(end, corner);
        var other = others.SelectMany(l => l).OrderBy(joint.DistanceTo).First();
        return OnFrame(other.DistanceTo(joint) < Reach ? other : joint, corner);
    }

    private static MapPoint OnFrame(MapPoint point, MapPoint corner) => new(OnFrame(point.X, corner.X), OnFrame(point.Y, corner.Y));

    private static double OnFrame(double value, double far) => value <= FrameReach ? 0 : value >= far - FrameReach ? far : value;

    private static IEnumerable<(MapPoint From, MapPoint To)> Edges(IReadOnlyList<MapPoint> line) => line.Zip(line.Skip(1), (a, b) => (a, b));

    private static MapPoint Nearest(MapPoint point, MapPoint from, MapPoint to)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var length = dx * dx + dy * dy;
        var part = length == 0 ? 0 : Math.Max(0, Math.Min(1, ((point.X - from.X) * dx + (point.Y - from.Y) * dy) / length));
        return new MapPoint(from.X + part * dx, from.Y + part * dy);
    }

    // Every point where edges meet or cross, with the points its edges lead to, without the loose ends that enclose nothing.
    private static Dictionary<MapPoint, List<MapPoint>> Joints(IReadOnlyList<List<MapPoint>> lines)
    {
        var edges = lines.SelectMany(Edges).ToList();
        var points = new List<MapPoint>();
        var on = edges.Select(_ => new List<MapPoint>()).ToList();
        for (var i = 0; i < edges.Count; i++)
        {
            var (from, to) = (Known(edges[i].From), Known(edges[i].To));
            foreach (var j in Enumerable.Range(0, edges.Count).Where(j => MayMeet(edges[i], edges[j])))
            {
                if (Nearest(from, edges[j].From, edges[j].To).DistanceTo(from) <= Same)
                    on[j].Add(from);
                if (Nearest(to, edges[j].From, edges[j].To).DistanceTo(to) <= Same)
                    on[j].Add(to);
                if (j > i && Crossing(edges[i], edges[j]) is { } crossing)
                {
                    on[i].Add(Known(crossing));
                    on[j].Add(Known(crossing));
                }
            }
        }

        var joints = new Dictionary<MapPoint, List<MapPoint>>();
        foreach (var (stops, edge) in on.Zip(edges, (stops, edge) => (stops, edge)))
        foreach (var (a, b) in Edges(stops.Distinct().OrderBy(edge.From.DistanceTo).ToList()))
        {
            Join(a, b);
            Join(b, a);
        }

        while (joints.Where(j => j.Value.Count == 1).Select(j => (MapPoint?)j.Key).FirstOrDefault() is { } loose)
        {
            joints[joints[loose][0]].Remove(loose);
            joints.Remove(loose);
        }

        return joints;

        MapPoint Known(MapPoint point)
        {
            foreach (var known in points)
                if (known.DistanceTo(point) <= Same)
                    return known;
            points.Add(point);
            return point;
        }

        void Join(MapPoint from, MapPoint to)
        {
            if (!joints.TryGetValue(from, out var others))
                joints[from] = others = [];
            if (!others.Contains(to))
                others.Add(to);
        }
    }

    // False for edges whose bounds lie apart.
    private static bool MayMeet((MapPoint From, MapPoint To) a, (MapPoint From, MapPoint To) b) =>
        Math.Min(a.From.X, a.To.X) <= Math.Max(b.From.X, b.To.X) + Same && Math.Min(b.From.X, b.To.X) <= Math.Max(a.From.X, a.To.X) + Same &&
        Math.Min(a.From.Y, a.To.Y) <= Math.Max(b.From.Y, b.To.Y) + Same && Math.Min(b.From.Y, b.To.Y) <= Math.Max(a.From.Y, a.To.Y) + Same;

    private static MapPoint? Crossing((MapPoint From, MapPoint To) a, (MapPoint From, MapPoint To) b)
    {
        var (ax, ay, bx, by) = (a.To.X - a.From.X, a.To.Y - a.From.Y, b.To.X - b.From.X, b.To.Y - b.From.Y);
        var turn = ax * by - ay * bx;
        if (turn == 0)
            return null;
        var (dx, dy) = (b.From.X - a.From.X, b.From.Y - a.From.Y);
        var (s, t) = ((dx * by - dy * bx) / turn, (dx * ay - dy * ax) / turn);
        return s is > 0 and < 1 && t is > 0 and < 1 ? new MapPoint(a.From.X + s * ax, a.From.Y + s * ay) : null;
    }

    // Walks along the edges, at each joint into the one next to where it came from, so each walk goes round one area: counterclockwise
    // round one enclosed by its edges, clockwise round the outside of edges that hang together.
    private static IEnumerable<IReadOnlyList<MapPoint>> Faces(Dictionary<MapPoint, List<MapPoint>> joints)
    {
        foreach (var pair in joints)
            pair.Value.Sort((a, b) => Direction(pair.Key, a).CompareTo(Direction(pair.Key, b)));
        var walked = new HashSet<(MapPoint, MapPoint)>();
        foreach (var start in joints.SelectMany(j => j.Value.Select(to => (From: j.Key, To: to))))
        {
            var corners = new List<MapPoint>();
            var (from, to) = start;
            while (walked.Add((from, to)))
            {
                corners.Add(from);
                var ways = joints[to];
                (from, to) = (to, ways[(ways.IndexOf(from) + ways.Count - 1) % ways.Count]);
            }

            if (corners.Count > 2)
                yield return corners;
        }
    }

    private static double Direction(MapPoint from, MapPoint to) => Math.Atan2(to.Y - from.Y, to.X - from.X);
}
