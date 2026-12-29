using System.Numerics;
using MercHavoc.Common.Driving;

namespace MercHavoc.Common.Piloting;

/// <summary>
///     The place a vehicle keeps to while it stands in a fight: the one its order gives it, or, without one or further from it
///     than a vehicle that has arrived is (<see cref="PlaceReached.Far" />), where it came to stand.
/// </summary>
public sealed class KeptPlace
{
    // How far the place given may move before the vehicle takes it anew.
    private const float Moved = 1f;

    private Vector2? _given;
    private Vector2? _place;

    /// <summary>True while the vehicle keeps to a place it took for <paramref name="given" />.</summary>
    public bool Keeps(Vector2 given) => _place != null && !HasMoved(given);

    /// <summary>
    ///     The place of a vehicle at <paramref name="position" /> whose order gives it <paramref name="given" />; null for
    ///     wherever it stands.
    /// </summary>
    public Vector2 For(Vector2 position, Vector2? given)
    {
        if (_place is { } place && !HasMoved(given))
            return place;
        _given = given;
        _place = place = given is { } to && Vector2.Distance(to, position) <= PlaceReached.Far ? to : position;
        return place;
    }

    /// <summary>Forgets the place.</summary>
    public void Leave() => _place = null;

    private bool HasMoved(Vector2? given) =>
        given.HasValue != _given.HasValue || given is { } now && Vector2.Distance(now, _given!.Value) > Moved;
}
