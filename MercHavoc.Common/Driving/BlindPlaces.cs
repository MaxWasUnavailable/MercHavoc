using System.Collections.Generic;
using System.Numerics;

namespace MercHavoc.Common.Driving;

/// <summary>
///     The places round an opponent that vehicles attacking it have given up, each after one stood there without sight of it for
///     <see cref="Patience" />. They are forgotten once the opponent is <see cref="SquadPositions.Shift" /> from where it was as
///     they were given up.
/// </summary>
public sealed class BlindPlaces
{
    /// <summary>How long a vehicle stands at a place without sight of its opponent before it gives the place up, in seconds.</summary>
    public const float Patience = 2f;

    /// <summary>How far round a place given up no other is taken.</summary>
    public const float Near = 7f;

    private readonly Dictionary<int, float> _since = new();
    private readonly List<Vector2> _places = [];
    private Vector2 _opponent;

    /// <summary>Takes note of where the opponent is.</summary>
    public void Around(Vector2 opponent)
    {
        if (Vector2.Distance(opponent, _opponent) < SquadPositions.Shift)
            return;
        _opponent = opponent;
        _places.Clear();
        _since.Clear();
    }

    /// <summary>
    ///     Takes note at <paramref name="time" /> of whether the vehicle <paramref name="id" />, whose place is
    ///     <paramref name="place" />, stands <paramref name="blind" />.
    /// </summary>
    public void See(int id, float time, Vector2 place, bool blind)
    {
        if (!blind)
        {
            _since.Remove(id);
            return;
        }

        if (!_since.TryGetValue(id, out var since))
            _since[id] = since = time;
        if (time - since < Patience)
            return;
        _places.Add(place);
        _since.Remove(id);
    }

    /// <summary>True for a point within <see cref="Near" /> of a place that was given up.</summary>
    public bool Holds(Vector2 point)
    {
        foreach (var place in _places)
            if (Vector2.Distance(place, point) < Near)
                return true;
        return false;
    }

    /// <summary>Forgets every place.</summary>
    public void Clear()
    {
        _places.Clear();
        _since.Clear();
    }
}
