using System;
using System.Numerics;
using MercHavoc.Common.Driving;

namespace MercHavoc.Common.Orders;

/// <summary>Where a unit looks for a spot to stand on.</summary>
/// <param name="Place">The unit's leader or the point it holds.</param>
/// <param name="Clear">The room to keep from <see cref="Place" />; 0 to stand on it as well.</param>
/// <param name="Leash">The furthest from <see cref="Place" /> to stand.</param>
/// <param name="From">Where the unit is.</param>
/// <param name="Threat">Where its opponent is.</param>
public readonly record struct CoverSearch(Vector2 Place, float Clear, float Leash, Vector2 From, Vector2 Threat);

/// <summary>
///     The spot an evasive unit stands on, of two rings of points round its place: in cover (<see cref="Cover" />) or fallen
///     back (<see cref="FallBack" />). A spot is kept until another serves clearly better.
/// </summary>
public sealed class CoverGround
{
    private const int Directions = 16;

    // What a unit of travel to a spot counts against a unit of distance from the opponent.
    private const float TravelWeight = 0.25f;

    // What a spot the opponent doesn't see is worth when falling back, in distance from the opponent.
    private const float HiddenWorth = 30f;

    // How much better another spot must be for the unit to leave the one it has.
    private const float Better = 6f;

    private Vector2? _spot;

    /// <summary>
    ///     The spot nearest to <paramref name="range" /> from the opponent, or to the place's own distance if that is further, with the opponent <paramref name="inSight" />, out of
    ///     its <paramref name="lane" /> of fire and where the unit can <paramref name="stand" />; null for none.
    /// </summary>
    public Vector2? Cover(CoverSearch search, float range, FireLane? lane, Func<Vector2, bool> stand, Func<Vector2, bool> inSight)
    {
        var distance = Math.Max(range, Vector2.Distance(search.Place, search.Threat));
        return Pick(search, spot => lane is { } fire && fire.Holds(spot) || !stand(spot) || !inSight(spot)
            ? null
            : -MathF.Abs(Vector2.Distance(spot, search.Threat) - distance));
    }

    /// <summary>
    ///     The spot furthest from the opponent where the unit can <paramref name="stand" />, one it doesn't have
    ///     <paramref name="inSight" /> before one it does; null for none.
    /// </summary>
    public Vector2? FallBack(CoverSearch search, Func<Vector2, bool> stand, Func<Vector2, bool> inSight) =>
        Pick(search, spot => stand(spot) ? Vector2.Distance(spot, search.Threat) + (inSight(spot) ? 0f : HiddenWorth) : null);

    /// <summary>Forgets the spot.</summary>
    public void Reset() => _spot = null;

    private Vector2? Pick(CoverSearch search, Func<Vector2, float?> worth)
    {
        Vector2? best = null;
        var most = float.NegativeInfinity;
        if (search.Clear <= 0f)
            Weigh(search.Place, 0f);
        for (var ring = 1; ring <= 2; ring++)
        {
            var radius = search.Leash * ring / 2f;
            if (radius < search.Clear)
                continue;
            for (var i = 0; i < Directions; i++)
            {
                var angle = i * 2f * MathF.PI / Directions;
                Weigh(search.Place + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius, 0f);
            }
        }

        if (_spot is { } kept && Vector2.Distance(kept, search.Place) is var off && off <= search.Leash + 1f && off >= search.Clear - 1f)
            Weigh(kept, Better);
        return _spot = best;

        void Weigh(Vector2 spot, float bonus)
        {
            if (worth(spot) is not { } value)
                return;
            value += bonus - Vector2.Distance(spot, search.From) * TravelWeight;
            if (value > most)
                (best, most) = (spot, value);
        }
    }
}
