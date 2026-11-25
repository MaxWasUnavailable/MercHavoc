using System;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Tells when a vehicle that is trying to move is stuck: it has moved less than <see cref="MinProgress" /> within
///     <see cref="Window" /> seconds. Each time it is found stuck counts as a strike, until <see cref="Reset" />.
/// </summary>
public sealed class StuckWatch
{
    private bool _watching;
    private float _anchorTime;
    private float _anchorX;
    private float _anchorY;

    /// <summary>A watch that calls a vehicle stuck once it moved less than <paramref name="minProgress" /> in <paramref name="window" /> seconds.</summary>
    public StuckWatch(float window, float minProgress)
    {
        if (window <= 0f || minProgress <= 0f)
            throw new ArgumentOutOfRangeException(window <= 0f ? nameof(window) : nameof(minProgress), "Must be positive");
        Window = window;
        MinProgress = minProgress;
    }

    /// <summary>The time in which the vehicle must make progress, in seconds.</summary>
    public float Window { get; }

    /// <summary>The distance that counts as progress.</summary>
    public float MinProgress { get; }

    /// <summary>The times the vehicle was found stuck since the last <see cref="Reset" />.</summary>
    public int Strikes { get; private set; }

    /// <summary>
    ///     Records the vehicle at (<paramref name="x" />, <paramref name="y" />) at <paramref name="time" /> while it is
    ///     trying to move at <paramref name="speed" /> units per second, half of which is progress enough for a slow one. True
    ///     if it is stuck: it then counts a strike and watches a new window from here.
    /// </summary>
    public bool Check(float time, float x, float y, float speed = float.PositiveInfinity)
    {
        if (!_watching || Distance(x, y) >= Math.Min(MinProgress, speed * Window / 2f))
        {
            Anchor(time, x, y);
            return false;
        }

        if (time - _anchorTime < Window)
            return false;

        Anchor(time, x, y);
        Strikes++;
        return true;
    }

    /// <summary>Stops watching while the vehicle isn't trying to move; the strikes stay.</summary>
    public void Pause() => _watching = false;

    /// <summary>Stops watching and clears the strikes, as when the vehicle got where it was going.</summary>
    public void Reset()
    {
        _watching = false;
        Strikes = 0;
    }

    private void Anchor(float time, float x, float y)
    {
        _watching = true;
        _anchorTime = time;
        _anchorX = x;
        _anchorY = y;
    }

    private float Distance(float x, float y)
    {
        var dx = x - _anchorX;
        var dy = y - _anchorY;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }
}
