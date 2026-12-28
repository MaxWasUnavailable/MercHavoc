using System;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     The way a squad's formation faces. It is drawn by its leader like a weight on a rope <see cref="Rope" /> long, so it comes
///     round over the ground the leader covers: a leader that sidesteps or draws back a little leaves it facing as it does, one
///     that walks back past the weight turns it about at once, and one that stands never turns it. While the squad faces an
///     opponent and the leader moves, the formation keeps within <see cref="Slack" /> degrees of that one instead: it turns no further than to there,
///     by up to <see cref="Rate" /> degrees a second, and turns about at once when that one is behind it, so the
///     members only change sides.
/// </summary>
public sealed class SquadFront
{
    /// <summary>The length of the rope the formation is drawn by.</summary>
    public const float Rope = 12f;

    /// <summary>How far off an opponent the formation may face, in degrees; its first pair still stands clear of the leader's line to it.</summary>
    public const float Slack = 45f;

    /// <summary>How fast the formation turns to an opponent, in degrees a second.</summary>
    public const float Rate = 45f;

    private Vector2 _drawn;
    private float _time;

    /// <summary>A formation facing along <paramref name="facing" /> behind a leader at <paramref name="leader" />.</summary>
    public SquadFront(Vector2 leader, Vector2 facing)
    {
        Facing = facing == Vector2.Zero ? Vector2.UnitX : Vector2.Normalize(facing);
        _drawn = leader - Facing * Rope;
    }

    /// <summary>The way the formation faces, of unit length.</summary>
    public Vector2 Facing { get; private set; }

    /// <summary>
    ///     Turns the formation at <paramref name="time" />, with its leader at <paramref name="leader" /> and an opponent at
    ///     <paramref name="threat" />, or null while none is known; the leader <paramref name="moves" /> or stands.
    /// </summary>
    public void Face(float time, Vector2 leader, Vector2? threat, bool moves)
    {
        var passed = time - _time;
        _time = time;
        if (threat is { } opponent && opponent != leader)
        {
            if (!moves)
                return;
            Turn(Vector2.Normalize(opponent - leader), Rate * passed);
        }
        else if (Vector2.Distance(leader, _drawn) >= Rope)
            Facing = Vector2.Normalize(leader - _drawn);
        else
            return;
        _drawn = leader - Facing * Rope;
    }

    private void Turn(Vector2 toward, float most)
    {
        var off = MathF.Atan2(Facing.X * toward.Y - Facing.Y * toward.X, Vector2.Dot(Facing, toward)) * 180f / MathF.PI;
        if (MathF.Abs(off) > 180f - Slack)
        {
            Facing = -Facing;
            return;
        }

        var over = MathF.Min(MathF.Abs(off) - Slack, most);
        if (over > 0f)
            Facing = Vector2.Normalize(Vector2.Transform(Facing, Matrix3x2.CreateRotation(MathF.Sign(off) * over * MathF.PI / 180f)));
    }
}
