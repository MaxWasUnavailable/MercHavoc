using System.Numerics;

namespace MercHavoc.Common.Tactics;

/// <summary>Where a vehicle's target went out of sight, for as long as the vehicle fires on at it (<see cref="FiresOn" />).</summary>
public sealed class LostTarget
{
    private Vector2? _at;
    private float _seenAt;

    /// <summary>Takes note of the target, in sight at <paramref name="at" /> at <paramref name="time" />.</summary>
    public void See(Vector2 at, float time) => (_at, _seenAt) = (at, time);

    /// <summary>Forgets the target, as once it is destroyed.</summary>
    public void Forget() => _at = null;

    /// <summary>Where the target was last in sight, up to <paramref name="seconds" /> ago at <paramref name="time" />; null after that.</summary>
    public Vector2? At(float time, float seconds) => time - _seenAt <= seconds ? _at : null;
}
