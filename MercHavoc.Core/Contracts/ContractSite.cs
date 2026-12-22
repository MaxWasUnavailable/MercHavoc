using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>A point of a contract's map its objectives and force can name (<see cref="ForcePlacementKind.Site" />), on the map as made.</summary>
/// <param name="X">How far right of the map's origin.</param>
/// <param name="Y">How far above the map's origin.</param>
public sealed record ContractSite(double X, double Y)
{
    /// <summary>Where it is on <paramref name="map" />, <paramref name="turned" /> by 180 degrees or as made.</summary>
    public Vector2 On(MapExtent map, bool turned)
    {
        var made = new Vector2((float)X, (float)Y);
        return turned ? 2 * map.Centre - made : made;
    }
}

/// <summary>
///     A named point of a contract's map its objectives and force can name: the one drawn for the contract
///     (<see cref="ForcePlacementKind.Points" />) or that of a name (<see cref="ForcePlacementKind.Point" />).
/// </summary>
/// <param name="Name">Its name, unique in its template.</param>
/// <param name="Place">Where it is.</param>
public sealed record ContractPoint(string Name, ContractSite Place)
{
    /// <summary>The most points a template has.</summary>
    public const int MaxPoints = 8;

    /// <summary>
    ///     The point <paramref name="placement" /> names among <paramref name="points" />, in the order they were drawn: the
    ///     first, or the one of its name; null when there is none.
    /// </summary>
    public static ContractPoint? At(IReadOnlyList<ContractPoint> points, ForcePlacement placement) =>
        points.FirstOrDefault(p => placement.Kind == ForcePlacementKind.Points || p.Name == placement.Target);
}

/// <summary>The route of a mission's escort to the contract's site (<see cref="ContractObjective.ToSite" />).</summary>
public static class EscortRoute
{
    /// <summary>
    ///     The points an escort at <paramref name="start" /> drives to <paramref name="site" />: the mission's
    ///     <paramref name="path" /> as far as its stretch nearest the site, then the site.
    /// </summary>
    public static IReadOnlyList<Vector2> To(Vector2 start, IReadOnlyList<Vector2> path, Vector2 site)
    {
        var points = path.Prepend(start).ToList();
        var stretch = Enumerable.Range(0, path.Count).OrderBy(i => Distance(site, points[i], points[i + 1])).FirstOrDefault();
        return path.Take(stretch).Append(site).ToList();
    }

    // How far a point is from the straight line between two others.
    private static float Distance(Vector2 point, Vector2 from, Vector2 to)
    {
        var way = to - from;
        var along = way == Vector2.Zero ? 0 : Math.Min(Math.Max(Vector2.Dot(point - from, way) / way.LengthSquared(), 0), 1);
        return Vector2.Distance(point, from + along * way);
    }
}
