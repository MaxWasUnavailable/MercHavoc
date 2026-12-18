using System.Collections.Generic;
using MercHavoc.Common.Driving;
using MercHavoc.Common.Units;
using UnityEngine;

namespace MercHavoc.Allies;

/// <summary>
///     The player's vehicle as one the player-side AI vehicles give way to (<see cref="GiveWay" />): where its body is, how it
///     moves and how far its hull reaches, measured once per body; once it has stood for a moment (<see cref="Standing" />), it
///     holds the places within its room.
/// </summary>
internal static class PlayerHull
{
    /// <summary>The room kept from the player's hull, wider than between AI vehicles: a player turns and stops at will.</summary>
    public const float Margin = 4f;

    private const int AvoidanceLayer = 20;
    private const int Directions = 16;
    private const float Far = 50f;

    private static readonly List<Collider2D> Colliders = [];
    private static Rigidbody2D? _body;
    private static float _reach;
    private static Standing _standing = new();

    /// <summary>The player's vehicle, or null while none is spawned.</summary>
    public static Passer? Passer()
    {
        var body = PlayerUnit.Body();
        if (body == null)
            return null;
        if (body != _body)
        {
            _body = body;
            _reach = Reach(body);
            _standing = new Standing();
        }

        return new Passer(AiSquads.Numeric(body.position), AiSquads.Numeric(body.linearVelocity), _reach, Margin,
            settled: _standing.Settled(Time.time, body.linearVelocity.magnitude));
    }

    // The furthest the body's solid colliders (its avoidance circle aside) reach from its centre, in the directions round it;
    // the hull is turned however the player left it, so its bounds would overstate a reach across the diagonal.
    private static float Reach(Rigidbody2D body)
    {
        body.GetAttachedColliders(Colliders);
        var centre = body.position;
        var reach = 0f;
        foreach (var collider in Colliders)
        {
            if (collider.isTrigger || collider.gameObject.layer == AvoidanceLayer)
                continue;
            for (var i = 0; i < Directions; i++)
            {
                var angle = i * Mathf.PI * 2f / Directions;
                var far = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Far;
                reach = Mathf.Max(reach, (collider.ClosestPoint(far) - centre).magnitude);
            }
        }

        Colliders.Clear();
        return reach > 0f ? reach : 1f;
    }
}
