using System;

namespace MercHavoc.Common.Driving;

/// <summary>
///     Tells when a vehicle paths on a wider grid than the one that fits it: from its <see cref="Strikes" />th stuck strike
///     on one way, for <see cref="Duration" /> seconds after each strike, so it gets round what it got stuck on and then
///     reaches places only the fitting grid reaches.
/// </summary>
public sealed class GridFallback
{
    private float _until = float.NegativeInfinity;

    /// <summary>A fallback from the <paramref name="strikes" />th strike on, for <paramref name="duration" /> seconds after each.</summary>
    public GridFallback(int strikes, float duration)
    {
        if (strikes <= 0 || duration <= 0f)
            throw new ArgumentOutOfRangeException(strikes <= 0 ? nameof(strikes) : nameof(duration), "Must be positive");
        Strikes = strikes;
        Duration = duration;
    }

    /// <summary>The strikes on one way from which the vehicle falls back.</summary>
    public int Strikes { get; }

    /// <summary>How long the fallback lasts after a strike, in seconds.</summary>
    public float Duration { get; }

    /// <summary>Records the vehicle's <paramref name="strikes" />th strike on its way at <paramref name="time" />.</summary>
    public void Strike(float time, int strikes)
    {
        if (strikes >= Strikes)
            _until = time + Duration;
    }

    /// <summary>Ends the fallback, as when the vehicle got where it was going.</summary>
    public void Reset() => _until = float.NegativeInfinity;

    /// <summary>True while the vehicle paths on the wider grid.</summary>
    public bool IsActive(float time) => time < _until;
}
