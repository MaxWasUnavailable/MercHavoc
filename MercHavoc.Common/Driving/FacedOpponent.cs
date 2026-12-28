using System.Collections.Generic;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Which of the opponents its members see a squad faces, or its engaging members stand round: the one it faces already, and the nearest when it faces none. It
///     takes another one when that is nearer than <see cref="Nearer" /> of the way to the one it faces, or when no member has
///     seen that one for <see cref="Memory" /> seconds.
/// </summary>
public sealed class FacedOpponent<T> where T : class
{
    /// <summary>How long a squad goes on facing an opponent that no member sees, in seconds.</summary>
    public const float Memory = 4f;

    /// <summary>The part of the distance to the one it faces within which another opponent takes its place.</summary>
    public const float Nearer = 0.85f;

    private float _seenAt;

    /// <summary>The opponent the squad faces; null for none.</summary>
    public T? Current { get; private set; }

    /// <summary>
    ///     Chooses at <paramref name="time" /> among the <paramref name="seen" /> opponents and their distances from the leader.
    /// </summary>
    public T? Choose(float time, IReadOnlyList<(T Opponent, float Distance)> seen)
    {
        T? nearest = null;
        var least = float.MaxValue;
        float? faced = null;
        for (var i = 0; i < seen.Count; i++)
        {
            var (opponent, distance) = seen[i];
            if (opponent == Current)
                faced = distance;
            if (distance >= least)
                continue;
            nearest = opponent;
            least = distance;
        }

        if (faced == null ? Current != null && time - _seenAt < Memory : least >= Nearer * faced)
        {
            if (faced != null)
                _seenAt = time;
            return Current;
        }

        _seenAt = time;
        return Current = nearest;
    }

    /// <summary>Forgets the opponent, as when it is out of the fight.</summary>
    public void Forget() => Current = null;
}
