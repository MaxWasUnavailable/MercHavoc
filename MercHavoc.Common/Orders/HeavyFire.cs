using System;
using System.Collections.Generic;

namespace MercHavoc.Common.Orders;

/// <summary>
///     Tells when a unit is hit hard: it lost <see cref="Share" /> of its condition within <see cref="Window" /> seconds. That
///     lasts until <see cref="Calm" /> seconds without such a loss.
/// </summary>
public sealed class HeavyFire
{
    /// <summary>The part of a unit's full condition whose loss counts as being hit hard.</summary>
    public const float Share = 0.15f;

    /// <summary>The seconds within which the loss counts.</summary>
    public const float Window = 3f;

    /// <summary>How many seconds the unit counts as hit hard after such a loss.</summary>
    public const float Calm = 5f;

    private readonly Queue<(float Time, float Condition)> _seen = new();
    private float _until = float.NegativeInfinity;

    /// <summary>
    ///     Records the unit's <paramref name="condition" /> (health, armor and shield left as a part of full) at
    ///     <paramref name="time" />. True while the unit is hit hard.
    /// </summary>
    public bool Observe(float time, float condition)
    {
        while (_seen.Count > 0 && time - _seen.Peek().Time > Window)
            _seen.Dequeue();
        _seen.Enqueue((time, condition));
        var most = condition;
        foreach (var seen in _seen)
            most = Math.Max(most, seen.Condition);
        if (most - condition >= Share)
            _until = time + Calm;
        return time < _until;
    }

    /// <summary>Forgets the losses.</summary>
    public void Reset()
    {
        _seen.Clear();
        _until = float.NegativeInfinity;
    }
}
