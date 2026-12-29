using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Piloting;

/// <summary>Whether a vehicle is under fire: it was hit, or a shot came at it, within the last <see cref="Lasting" /> seconds.</summary>
public sealed class UnderFire
{
    /// <summary>How long a vehicle counts as under fire after a hit or a shot, in seconds.</summary>
    public const float Lasting = 4f;

    /// <summary>The room between hull and shot below which the shot comes at the vehicle.</summary>
    public const float Room = 1f;

    /// <summary>How long before a shot is there it comes at the vehicle, in seconds.</summary>
    public const float Notice = 1.2f;

    private float _last = float.NegativeInfinity;

    /// <summary>True while the vehicle is under fire at <paramref name="time" />.</summary>
    public bool Is(float time) => time - _last <= Lasting;

    /// <summary>Takes note of a hit on the vehicle.</summary>
    public void Hit(float time) => _last = time;

    /// <summary>
    ///     Takes note of those of <paramref name="shots" /> that come at the vehicle at <paramref name="position" />, whose hull
    ///     reaches <paramref name="hull" /> from its centre.
    /// </summary>
    public void See(IReadOnlyList<IncomingShot> shots, Vector2 position, float hull, float time)
    {
        for (var i = 0; i < shots.Count; i++)
            if (shots[i].Reaches(position, hull + Room, out _) < Notice)
                _last = time;
    }
}
