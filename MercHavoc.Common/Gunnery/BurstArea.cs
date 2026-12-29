using System;
using System.Numerics;

namespace MercHavoc.Common.Gunnery;

/// <summary>
///     Where a shot that goes off at a distance set as it is fired does damage: all round the stretch of its way on which it can
///     go off.
/// </summary>
/// <param name="Near">The nearest point at which the shot can go off.</param>
/// <param name="Far">The furthest point at which it can go off.</param>
/// <param name="Radius">How far from there its burst reaches.</param>
/// <param name="Seconds">How long the shot flies.</param>
public readonly record struct BurstArea(Vector2 Near, Vector2 Far, float Radius, float Seconds)
{
    /// <summary>
    ///     The area of a shot fired from <paramref name="from" /> the way <paramref name="way" /> points, set to go off
    ///     <paramref name="distance" /> away.
    /// </summary>
    /// <param name="from">The muzzle.</param>
    /// <param name="way">The way the muzzle points, of any length but zero.</param>
    /// <param name="distance">How far off the shot is set to go off.</param>
    /// <param name="fuse">How the weapon keeps to that distance.</param>
    /// <param name="spread">The angle the weapon's shots spread over, in degrees.</param>
    /// <param name="radius">How far the burst reaches.</param>
    /// <param name="flight">The seconds the shot takes to a distance.</param>
    public static BurstArea Of(Vector2 from, Vector2 way, float distance, BurstFuse fuse, float spread, float radius, Func<float, float> flight)
    {
        var (near, far) = fuse.GoesOff(distance);
        var ahead = Vector2.Normalize(way);
        return new BurstArea(from + ahead * near, from + ahead * far, radius + far * (float)Math.Sin(spread / 2f * Math.PI / 180f), flight(far));
    }

    /// <summary>The middle of the area.</summary>
    public Vector2 Middle => (Near + Far) / 2f;

    /// <summary>How far from <see cref="Middle" /> something can be, at a speed up to <paramref name="speed" />, to be in the area by the time the shot goes off.</summary>
    public float Within(float speed) => Vector2.Distance(Near, Far) / 2f + Radius + speed * Seconds;

    /// <summary>The point nearest to <paramref name="at" /> at which the shot can go off.</summary>
    public Vector2 Nearest(Vector2 at) => Nearest(at, Near, Far);

    /// <summary>
    ///     True if the burst reaches something at <paramref name="at" /> that drives on at <paramref name="velocity" />, wherever on its
    ///     way it is when the shot goes off.
    /// </summary>
    public bool Reaches(Vector2 at, Vector2 velocity)
    {
        var to = at + velocity * Seconds;
        return Crosses(at, to) || Math.Min(Math.Min(Off(at, Near, Far), Off(to, Near, Far)), Math.Min(Off(Near, at, to), Off(Far, at, to))) <= Radius;
    }

    private bool Crosses(Vector2 a, Vector2 b) =>
        Side(Near, Far, a) * Side(Near, Far, b) < 0f && Side(a, b, Near) * Side(a, b, Far) < 0f;

    // Positive for a point left of the line from a to b, negative right of it.
    private static float Side(Vector2 a, Vector2 b, Vector2 point) => (b.X - a.X) * (point.Y - a.Y) - (b.Y - a.Y) * (point.X - a.X);

    private static float Off(Vector2 point, Vector2 a, Vector2 b) => Vector2.Distance(point, Nearest(point, a, b));

    private static Vector2 Nearest(Vector2 point, Vector2 a, Vector2 b)
    {
        var along = b - a;
        var length = along.LengthSquared();
        return length <= 0f ? a : a + along * Math.Max(0f, Math.Min(1f, Vector2.Dot(point - a, along) / length));
    }
}

/// <summary>How a weapon that sets its shots off at a distance keeps to it (the game's <c>DynamicWeaponRange</c>).</summary>
/// <param name="Least">The shortest distance.</param>
/// <param name="Most">The longest distance.</param>
/// <param name="Scatter">The part of the distance asked for by which a shot can go off nearer or further.</param>
public readonly record struct BurstFuse(float Least, float Most, float Scatter)
{
    /// <summary>The nearest and the furthest a shot set to go off <paramref name="distance" /> away does so.</summary>
    public (float Near, float Far) GoesOff(float distance)
    {
        var scatter = distance * Scatter;
        var set = Math.Min(Math.Max(distance, Least + scatter), Most);
        return (set - scatter, set + scatter);
    }
}
