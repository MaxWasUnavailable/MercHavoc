using System;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Tells when a vehicle that is trying to move is stuck: for <see cref="Window" /> seconds it made too little progress.
///     Progress is its distance from where it last moved <see cref="MinProgress" /> from, as a part of
///     <see cref="MinProgress" />, plus, for a vehicle whose heading is given, its turn within the window as a part of
///     <see cref="MinTurn" />; turning counts for at most <see cref="TurnLimit" /> seconds without moving
///     <see cref="MinProgress" />. Each time it is found stuck counts as a strike, until <see cref="Reset" />.
/// </summary>
public sealed class StuckWatch
{
    private bool _watching;
    private float _anchorTime;
    private float _anchorX;
    private float _anchorY;
    private float _anchorHeading;
    private float _movedTime;

    /// <summary>
    ///     A watch that calls a vehicle stuck once it made less progress than moving <paramref name="minProgress" /> or turning
    ///     <paramref name="minTurn" /> degrees in <paramref name="window" /> seconds, turning counting for at most
    ///     <paramref name="turnLimit" /> seconds without moving.
    /// </summary>
    public StuckWatch(float window, float minProgress, float minTurn = float.PositiveInfinity, float turnLimit = 0f)
    {
        if (window <= 0f || minProgress <= 0f || minTurn <= 0f)
            throw new ArgumentOutOfRangeException(window <= 0f ? nameof(window) : minProgress <= 0f ? nameof(minProgress) : nameof(minTurn),
                "Must be positive");
        Window = window;
        MinProgress = minProgress;
        MinTurn = minTurn;
        TurnLimit = turnLimit;
    }

    /// <summary>The time in which the vehicle must make progress, in seconds.</summary>
    public float Window { get; }

    /// <summary>The distance that counts as progress.</summary>
    public float MinProgress { get; }

    /// <summary>The turn in degrees that counts as progress, for a vehicle whose heading is given.</summary>
    public float MinTurn { get; }

    /// <summary>How long turning counts as progress while the vehicle doesn't move, in seconds.</summary>
    public float TurnLimit { get; }

    /// <summary>The times the vehicle was found stuck since the last <see cref="Reset" />.</summary>
    public int Strikes { get; private set; }

    /// <summary>
    ///     Records the vehicle at (<paramref name="x" />, <paramref name="y" />) facing <paramref name="heading" /> degrees
    ///     (null to leave turning out) at <paramref name="time" /> while it is trying to move at <paramref name="speed" />
    ///     units per second, half of which is progress enough for a slow one. True if it is stuck: it then counts a strike and
    ///     watches a new window from here.
    /// </summary>
    public bool Check(float time, float x, float y, float speed = float.PositiveInfinity, float? heading = null)
    {
        var reach = Math.Min(MinProgress, speed * Window / 2f);
        if (!_watching || Distance(x, y) >= reach)
        {
            Anchor(time, x, y, heading);
            return false;
        }

        if (heading is { } turned && time - _movedTime < TurnLimit && Distance(x, y) / reach + Turn(turned) / MinTurn >= 1f)
        {
            _anchorTime = time;
            _anchorHeading = turned;
            return false;
        }

        if (time - _anchorTime < Window)
            return false;

        Anchor(time, x, y, heading);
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

    private void Anchor(float time, float x, float y, float? heading)
    {
        _watching = true;
        _anchorTime = time;
        _movedTime = time;
        _anchorX = x;
        _anchorY = y;
        _anchorHeading = heading ?? 0f;
    }

    private float Distance(float x, float y)
    {
        var dx = x - _anchorX;
        var dy = y - _anchorY;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    private float Turn(float heading)
    {
        var turn = Math.Abs(heading - _anchorHeading) % 360f;
        return turn > 180f ? 360f - turn : turn;
    }
}
