namespace MercHavoc.Common.Driving;

/// <summary>
///     Whether a vehicle has stood long enough to hold the places near it (<see cref="Passer.Settled" />): slower than
///     <see cref="GiveWay.Moving" /> for <see cref="Settle" /> seconds without a break, so one that creeps or only
///     pauses holds nothing.
/// </summary>
public sealed class Standing
{
    /// <summary>How long a vehicle stands before it holds places, in seconds.</summary>
    public const float Settle = 2f;

    private float _movingAt = float.NegativeInfinity;

    /// <summary>Records the vehicle's <paramref name="speed" /> at <paramref name="time" />; true once it has stood for <see cref="Settle" />.</summary>
    public bool Settled(float time, float speed)
    {
        if (speed >= GiveWay.Moving)
            _movingAt = time;
        return time - _movingAt >= Settle;
    }
}
