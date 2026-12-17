using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>A squad member as its roaming sees it: where it is, the way it faces, and whether it can turn on the spot.</summary>
public readonly struct SquadMover
{
    /// <summary>A vehicle at <paramref name="position" /> facing along <paramref name="facing" />.</summary>
    public SquadMover(Vector2 position, Vector2 facing, bool turnsInPlace)
    {
        Position = position;
        Facing = facing;
        TurnsInPlace = turnsInPlace;
    }

    /// <summary>Where the vehicle is.</summary>
    public Vector2 Position { get; }

    /// <summary>The way its hull faces.</summary>
    public Vector2 Facing { get; }

    /// <summary>True for a walker, which roams to points all round it; tanks and wheeled vehicles roam to points ahead.</summary>
    public bool TurnsInPlace { get; }
}

/// <summary>
///     Where a squad member roams around its formation slot: once it has stood at its point for a dwell
///     (<see cref="MinDwell" /> to <see cref="MaxDwell" /> seconds), or failed to get there within <see cref="Timeout" />,
///     it moves on to a random point within the roam radius of the slot, at least <see cref="MinHop" /> from where it is
///     and, for a vehicle that can't turn on the spot, ahead of it if there is such a point. The point is held as an
///     <see cref="Offset" /> from the slot, so it moves with the slot.
/// </summary>
public sealed class SquadRoam
{
    /// <summary>The least distance from the vehicle to a new point.</summary>
    public const float MinHop = 6f;

    /// <summary>The shortest stay at a point, in seconds.</summary>
    public const float MinDwell = 2f;

    /// <summary>The longest stay at a point, in seconds.</summary>
    public const float MaxDwell = 5f;

    /// <summary>The time to reach a point before the vehicle moves on to another, in seconds.</summary>
    public const float Timeout = 12f;

    private const int Candidates = 32;

    private readonly Random _random;
    private float? _dwellUntil;
    private float? _pickedAt;

    /// <summary>A roam that draws its points and dwells from <paramref name="random" />.</summary>
    public SquadRoam(Random random) => _random = random;

    /// <summary>Where the vehicle roams to, from its slot; zero for the slot itself.</summary>
    public Vector2 Offset { get; private set; }

    /// <summary>
    ///     Moves the roam on at <paramref name="time" /> for <paramref name="mover" /> with its slot at
    ///     <paramref name="slot" />, <paramref name="arrived" /> while it stands at its point. A new point lies within
    ///     <paramref name="radius" /> of the slot (no roaming for none) and passes <paramref name="allowed" />; without
    ///     such a point the vehicle goes back to the slot.
    /// </summary>
    public void Step(float time, Vector2 slot, float radius, SquadMover mover, bool arrived, Func<Vector2, bool> allowed)
    {
        if (radius <= 0f)
        {
            Return();
            return;
        }

        if (!arrived)
        {
            _dwellUntil = null;
            if (time - _pickedAt >= Timeout)
                Pick(time, slot, radius, mover, allowed);
            return;
        }

        _dwellUntil ??= time + MinDwell + (MaxDwell - MinDwell) * (float)_random.NextDouble();
        if (time >= _dwellUntil)
            Pick(time, slot, radius, mover, allowed);
    }

    /// <summary>Sends the vehicle back to its slot, as when the leader moves off.</summary>
    public void Return()
    {
        Offset = Vector2.Zero;
        _dwellUntil = null;
        _pickedAt = null;
    }

    private void Pick(float time, Vector2 slot, float radius, SquadMover mover, Func<Vector2, bool> allowed)
    {
        var points = new Vector2[Candidates];
        for (var i = 0; i < points.Length; i++)
            points[i] = slot + InDisc(radius);

        var point = Find(points, mover, true, allowed) ?? Find(points, mover, false, allowed);
        Return();
        if (point == null)
            return;
        Offset = point.Value - slot;
        _pickedAt = time;
    }

    private static Vector2? Find(Vector2[] points, SquadMover mover, bool ahead, Func<Vector2, bool> allowed)
    {
        foreach (var point in points)
        {
            var hop = point - mover.Position;
            if (hop.Length() < MinHop || ahead && !mover.TurnsInPlace && Vector2.Dot(hop, mover.Facing) <= 0f)
                continue;
            if (allowed(point))
                return point;
        }

        return null;
    }

    private Vector2 InDisc(float radius)
    {
        var angle = (float)(_random.NextDouble() * 2 * Math.PI);
        var length = radius * MathF.Sqrt((float)_random.NextDouble());
        return new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * length;
    }
}
