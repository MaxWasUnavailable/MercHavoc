using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace MercHavoc.Core.Contracts;

/// <summary>A unit driving in a column.</summary>
/// <param name="Position">Where it is.</param>
/// <param name="Remaining">The way it has left on the column's route (<see cref="RouteProgress.Remaining" />).</param>
/// <param name="Stalled">True while it gets nowhere (<see cref="ColumnStall" />).</param>
public sealed record ColumnUnit(Vector2 Position, float Remaining, bool Stalled);

/// <summary>
///     How the units of a column keep apart on their route: each eases off and holds behind those that have less of the way
///     left, except stalled ones, which it passes. The unit with the least way left is never held.
/// </summary>
public static class ColumnSpacing
{
    /// <summary>How near a unit comes to the one ahead before it holds.</summary>
    public const float Hold = 10f;

    /// <summary>How far from the one ahead a unit drives freely.</summary>
    public const float Clear = 18f;

    // Below this share of its speed a unit holds instead.
    private const float Creep = 0.25f;

    /// <summary>The share of its speed each unit drives at, from 0 to 1, in the order of <paramref name="units" />.</summary>
    public static IReadOnlyList<float> Throttles(IReadOnlyList<ColumnUnit> units) =>
        units.Select((unit, index) => units
            .Where((other, place) => !other.Stalled && (other.Remaining < unit.Remaining || other.Remaining == unit.Remaining && place < index))
            .Select(other => Behind(Vector2.Distance(unit.Position, other.Position)))
            .DefaultIfEmpty(1f).Min()).ToList();

    /// <summary>The share of its speed a unit drives at with the one ahead <paramref name="gap" /> away.</summary>
    public static float Behind(float gap)
    {
        var throttle = (gap - Hold) / (Clear - Hold);
        return throttle < Creep ? 0f : Math.Min(throttle, 1f);
    }
}

/// <summary>
///     Tells when a column's unit gets nowhere: since it last got <see cref="Away" /> from where it was it has driven for
///     its patience (a convoy's <see cref="Patience" />), and should have covered twice that distance. Time spent holding doesn't count, and
///     doesn't start the count afresh either, so units that take turns at holding each other up stall too.
/// </summary>
/// <param name="backOff">How far the unit may back off when it is stuck.</param>
/// <param name="patience">How long the unit drives without getting away before it stalls, in seconds.</param>
public sealed class ColumnStall(float backOff, float patience = ColumnStall.Patience)
{
    /// <summary>How long a convoy's unit drives without getting away before it stalls, in seconds.</summary>
    public const float Patience = 15f;

    /// <summary>The least distance that counts as getting away.</summary>
    public const float MinAway = 8f;

    private Vector2? _anchor;
    private float _last;
    private float _driven;
    private float _due;

    /// <summary>The distance that counts as getting away, more than the unit backs off.</summary>
    public float Away { get; } = Math.Max(MinAway, backOff);

    /// <summary>True while the unit gets nowhere.</summary>
    public bool Stalled { get; private set; }

    /// <summary>
    ///     Records the unit at <paramref name="position" /> at <paramref name="time" />, driving at
    ///     <paramref name="speed" /> units per second with a free way since the last time, or holding at 0. True when it
    ///     stalls, and whenever it has driven for another <see cref="Patience" /> and distance since.
    /// </summary>
    public bool Update(float time, Vector2 position, float speed)
    {
        if (_anchor is not { } anchor || Vector2.Distance(anchor, position) >= Away)
        {
            _anchor = position;
            Stalled = false;
            Restart(time);
            return false;
        }

        if (speed > 0f)
        {
            _driven += time - _last;
            _due += speed * (time - _last);
        }

        _last = time;
        if (_driven < patience || _due < 2f * Away)
            return false;
        Stalled = true;
        Restart(time);
        return true;
    }

    private void Restart(float time)
    {
        _last = time;
        _driven = 0f;
        _due = 0f;
    }
}
