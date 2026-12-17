using System;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Tells when a vehicle is stuck for good: its <see cref="Strikes" />th stuck strike without leaving
///     <see cref="Radius" /> of where the first of them was. It tells once, until a strike elsewhere or <see cref="Reset" />.
/// </summary>
public sealed class StuckForGood
{
    private int _count;
    private float _x;
    private float _y;

    /// <summary>A watch that tells at the <paramref name="strikes" />th strike within <paramref name="radius" /> of the first.</summary>
    public StuckForGood(int strikes, float radius)
    {
        if (strikes <= 0 || radius <= 0f)
            throw new ArgumentOutOfRangeException(strikes <= 0 ? nameof(strikes) : nameof(radius), "Must be positive");
        Strikes = strikes;
        Radius = radius;
    }

    /// <summary>The strikes in one place that make a vehicle stuck for good.</summary>
    public int Strikes { get; }

    /// <summary>How far from the first strike the others count as in one place.</summary>
    public float Radius { get; }

    /// <summary>Records a strike at (<paramref name="x" />, <paramref name="y" />). True if the vehicle is now stuck for good.</summary>
    public bool Strike(float x, float y)
    {
        var dx = x - _x;
        var dy = y - _y;
        if (_count == 0 || dx * dx + dy * dy > Radius * Radius)
        {
            _count = 0;
            _x = x;
            _y = y;
        }

        return ++_count == Strikes;
    }

    /// <summary>Counts afresh, as when the vehicle got where it was going.</summary>
    public void Reset() => _count = 0;
}
