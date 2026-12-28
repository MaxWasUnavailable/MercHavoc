using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     The way a squad's formation faces: toward an opponent it knows of, for <see cref="Memory" /> seconds after it lost it, and
///     else the way its leader heads. It turns once that way is more than <see cref="Slack" /> degrees off, by
///     <see cref="Rate" /> degrees a second, so the members' places swing round no faster than they can drive; about-faces
///     (<see cref="AboutFace" />) it makes at once, since the places at its sides then stay where they are.
/// </summary>
public sealed class SquadFront
{
    /// <summary>How long the formation goes on facing where it last knew an opponent, in seconds.</summary>
    public const float Memory = 4f;

    /// <summary>How far off the formation may face before it turns, in degrees.</summary>
    public const float Slack = 20f;

    /// <summary>How fast the formation turns, in degrees a second.</summary>
    public const float Rate = 45f;

    /// <summary>The turn the formation makes at once, in degrees.</summary>
    public const float AboutFace = 135f;

    private const float Faced = 1f;

    private Vector2 _threat;
    private float _threatUntil = float.NegativeInfinity;
    private float? _last;
    private bool _turning;

    /// <summary>The way the formation faces, of unit length; zero until it knows of any.</summary>
    public Vector2 Facing { get; private set; }

    /// <summary>
    ///     Turns the formation at <paramref name="time" />, with its leader heading along <paramref name="heading" /> and the
    ///     opponent <paramref name="threat" /> away from the leader, or null while none is known.
    /// </summary>
    public void Face(float time, Vector2 heading, Vector2? threat)
    {
        if (threat is { } known && known != Vector2.Zero)
        {
            _threat = known;
            _threatUntil = time + Memory;
        }

        var passed = time - (_last ?? time);
        _last = time;
        var toward = time < _threatUntil ? _threat : heading;
        if (toward == Vector2.Zero)
            return;
        toward = Vector2.Normalize(toward);
        if (Facing == Vector2.Zero)
        {
            Facing = toward;
            return;
        }

        var off = MathF.Atan2(Facing.X * toward.Y - Facing.Y * toward.X, Vector2.Dot(Facing, toward)) * 180f / MathF.PI;
        _turning = MathF.Abs(off) > (_turning ? Faced : Slack);
        if (!_turning)
            return;
        var step = MathF.Abs(off) >= AboutFace ? off : Math.Clamp(off, -Rate * passed, Rate * passed);
        Facing = Vector2.Normalize(Vector2.Transform(Facing, Matrix3x2.CreateRotation(step * MathF.PI / 180f)));
    }
}
