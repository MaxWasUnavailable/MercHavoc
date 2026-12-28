using System;
using System.Numerics;

namespace MercHavoc.Common.Piloting;

/// <summary>
///     The steps from side to side of a vehicle that stands in a fight: across the line to its opponent, to one side of its place
///     and then the other, with a rest after each. One that hits have pushed further than <see cref="Reach" /> off its place steps
///     back at once.
/// </summary>
/// <param name="number">The vehicle's number, by which vehicles side by side don't step at the same time.</param>
public sealed class Sidestep(int number)
{
    /// <summary>The furthest from its place a vehicle goes.</summary>
    public const float Reach = 3f;

    // How far to a side a step leads, how near its end it is over, and the longest it takes, in seconds.
    private const float Length = 2.4f;
    private const float Near = 0.8f;
    private const float Longest = 1.5f;

    // The rests between steps, in seconds, and the part of the span between them by which one is off the one before.
    private const float ShortRest = 0.6f;
    private const float LongRest = 1.6f;
    private const float Apart = 0.618f;

    private int _steps = number;
    private Vector2? _to;
    private float _until;
    private float? _rested;

    /// <summary>
    ///     Where the vehicle at <paramref name="position" /> steps to at <paramref name="time" />, with its place at
    ///     <paramref name="place" /> and its opponent at <paramref name="opponent" />; null while it rests, or with neither side
    ///     <paramref name="open" /> to stand at.
    /// </summary>
    public Vector2? Next(float time, Vector2 position, Vector2 place, Vector2 opponent, Func<Vector2, bool> open)
    {
        _rested ??= time + Rest;
        if (_to is { } to)
        {
            if (Vector2.Distance(position, to) > Near && time < _until && open(to))
                return to;
            _to = null;
            _rested = time + Rest;
        }

        if (time < _rested && Vector2.Distance(position, place) <= Reach || opponent == place)
            return null;

        var way = Vector2.Normalize(opponent - place);
        var left = new Vector2(-way.Y, way.X) * Length;
        for (var i = 0; i < 2; i++)
        {
            _steps++;
            var side = place + (_steps % 2 == 0 ? left : -left);
            if (Vector2.Distance(position, side) <= Near || !open(side))
                continue;
            _until = time + Longest;
            return _to = side;
        }

        _rested = time + ShortRest;
        return null;
    }

    /// <summary>Ends the step; the next one comes after a rest.</summary>
    public void Reset()
    {
        _to = null;
        _rested = null;
    }

    private float Rest => ShortRest + (LongRest - ShortRest) * (_steps * Apart % 1f);
}
