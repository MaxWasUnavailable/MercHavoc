using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     How a vehicle steers to a place on the other side of a round room, such as the room kept from its leader's hull: along
///     the tangent to the room (<see cref="RoundWay" />), on the shorter side. It keeps to the side it took until the way to
///     the place is clear of the room or the trip is over (<see cref="Forget" />), and changes side when an obstacle is there.
/// </summary>
public sealed class RoundTrip
{
    // How far round the room from the vehicle the point it steers for lies at least, in radians.
    private const float Step = MathF.PI / 6f;

    private float _side;

    /// <summary>
    ///     The point to steer for from <paramref name="from" /> to <paramref name="to" /> round the room of
    ///     <paramref name="radius" /> about <paramref name="centre" />: <paramref name="to" /> itself where the straight way keeps
    ///     clear of the room, and where <paramref name="clear" /> says that neither side is open.
    /// </summary>
    public Vector2 Toward(Vector2 from, Vector2 to, Vector2 centre, float radius, Func<Vector2, bool> clear)
    {
        var (a, b) = (from - centre, to - centre);
        var distance = a.Length();
        if (distance == 0f || b.Length() <= radius || RoundWay.Passing(centre, from, to) >= radius)
        {
            _side = 0f;
            return to;
        }

        var between = MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b));
        var tangent = distance <= radius ? 0f : MathF.Acos(radius / distance);
        var round = MathF.Max(tangent, Step);
        if (round >= MathF.Abs(between))
            return to;
        if (_side == 0f)
            _side = between < 0f ? -1f : 1f;
        if (clear(Point(_side)))
            return Point(_side);
        if (!clear(Point(-_side)))
            return to;
        _side = -_side;
        return Point(_side);

        Vector2 Point(float side) => centre + Vector2.Transform(a / distance * radius / MathF.Cos(round - tangent), Matrix3x2.CreateRotation(side * round));
    }

    /// <summary>Ends the trip: the next one takes the shorter side.</summary>
    public void Forget() => _side = 0f;
}
