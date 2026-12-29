using System.Collections.Generic;

namespace MercHavoc.Common.Driving;

/// <summary>How long each of the vehicles on one order has been without a place to carry it out from.</summary>
public sealed class Placeless
{
    /// <summary>How long a vehicle goes without a place before it gives the order up, in seconds.</summary>
    public const float Patience = 3f;

    private readonly Dictionary<int, float> _since = new();

    /// <summary>
    ///     Takes note at <paramref name="time" /> of whether the vehicle <paramref name="id" /> is <paramref name="placed" />; true
    ///     once it has had no place for <see cref="Patience" />.
    /// </summary>
    public bool GivesUp(int id, float time, bool placed)
    {
        if (placed)
        {
            _since.Remove(id);
            return false;
        }

        if (!_since.TryGetValue(id, out var since))
            _since[id] = since = time;
        return time - since >= Patience;
    }
}
