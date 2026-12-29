using System;
using System.Numerics;

namespace MercHavoc.Common.Gunnery;

/// <summary>
///     How a target moves, read from where it is from one look to the next, whatever moves it. The velocity follows a change with
///     a short delay (<see cref="Settling" />), so neither a walker's gait nor a sudden turn makes an aim jump.
/// </summary>
public sealed class TargetMotion
{
    /// <summary>How long the velocity takes to follow most of a change, in seconds.</summary>
    public const float Settling = 0.15f;

    // A target not looked at for this long is looked at afresh, in seconds.
    private const float Lost = 0.5f;

    private int? _target;
    private Vector2 _at;
    private float _time;
    private bool _moved;

    /// <summary>The target's velocity in units per second; zero until it has been looked at twice.</summary>
    public Vector2 Velocity { get; private set; }

    /// <summary>Takes note that <paramref name="target" /> is at <paramref name="position" /> at <paramref name="time" />.</summary>
    public void See(int target, Vector2 position, float time)
    {
        var passed = time - _time;
        if (target != _target || passed > Lost)
        {
            Velocity = Vector2.Zero;
            _moved = false;
        }
        else if (passed <= 0f)
        {
            return;
        }
        else
        {
            var velocity = (position - _at) / passed;
            Velocity = _moved ? Vector2.Lerp(velocity, Velocity, (float)Math.Exp(-passed / Settling)) : velocity;
            _moved = true;
        }

        (_target, _at, _time) = (target, position, time);
    }
}
