using System;
using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     The opponents a squad knows of: those it has seen, each where it last saw it (<see cref="LastSeen" />), until it has lost
///     them or they are out of the fight.
/// </summary>
/// <param name="fights">True for an opponent that is still in the fight.</param>
public sealed class KnownOpponents<T>(Func<T, bool> fights) where T : class
{
    private readonly Dictionary<T, LastSeen> _known = new();
    private readonly HashSet<T> _seen = [];
    private readonly List<T> _gone = [];

    /// <summary>
    ///     Takes note at <paramref name="time" /> of the opponents <paramref name="seen" /> and where they are, and of the places
    ///     of the others, which are <paramref name="inSight" /> or not.
    /// </summary>
    public void Observe(float time, IReadOnlyList<(T Opponent, Vector2 At)> seen, Func<Vector2, bool> inSight)
    {
        _seen.Clear();
        foreach (var (opponent, at) in seen)
        {
            _seen.Add(opponent);
            if (!_known.TryGetValue(opponent, out var last))
                _known[opponent] = last = new LastSeen(at);
            last.Observe(time, at, true);
        }

        _gone.Clear();
        foreach (var (opponent, last) in _known)
        {
            if (!_seen.Contains(opponent))
                last.Observe(time, null, inSight(last.At));
            if (last.Lost || !fights(opponent))
                _gone.Add(opponent);
        }

        foreach (var opponent in _gone)
            _known.Remove(opponent);
    }

    /// <summary>True while the squad has <paramref name="opponent" /> in sight, as of when it last looked.</summary>
    public bool Sees(T opponent) => _seen.Contains(opponent);

    /// <summary>Where <paramref name="opponent" /> was last seen; null for one the squad doesn't know of.</summary>
    public Vector2? At(T opponent) => _known.TryGetValue(opponent, out var last) && fights(opponent) ? last.At : null;

    /// <summary>
    ///     The known opponent last seen nearest to <paramref name="point" />, within <paramref name="radius" />, one that is
    ///     <paramref name="wanted" /> before any other; null for none.
    /// </summary>
    public T? Nearest(Vector2 point, float radius, Func<T, bool>? wanted = null)
    {
        T? nearest = null;
        var least = radius;
        var found = false;
        foreach (var (opponent, last) in _known)
        {
            var distance = Vector2.Distance(last.At, point);
            if (distance > radius || !fights(opponent))
                continue;
            var isWanted = wanted?.Invoke(opponent) == true;
            if (isWanted == found ? distance > least : found)
                continue;
            (nearest, least, found) = (opponent, distance, isWanted);
        }

        return nearest;
    }

    /// <summary>The opponents the squad knows of that are still in the fight, as it last saw them.</summary>
    public IEnumerable<Sighting<T>> Sightings()
    {
        foreach (var (opponent, last) in _known)
            if (fights(opponent))
                yield return new Sighting<T>(opponent, last.At, last.Time, _seen.Contains(opponent));
    }
}

/// <summary>An opponent as a squad last saw it.</summary>
/// <param name="Opponent">The opponent.</param>
/// <param name="At">Where it was.</param>
/// <param name="Time">When that was.</param>
/// <param name="InSight">True while the squad has it in sight, as of when it last looked.</param>
public readonly record struct Sighting<T>(T Opponent, Vector2 At, float Time, bool InSight) where T : class;
