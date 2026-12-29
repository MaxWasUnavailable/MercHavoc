using System.Collections.Generic;

namespace MercHavoc.Common.Gunnery;

/// <summary>
///     Whether a vehicle has had time to react to its target. Every target takes a reaction of its own, once: one that was the
///     target within <see cref="Memory" /> seconds is still known, so a vehicle whose nearest target keeps changing fires all the
///     same.
/// </summary>
public sealed class Reaction
{
    /// <summary>How long a target is known after it was last the target, in seconds.</summary>
    public const float Memory = 4f;

    private readonly Dictionary<int, (float Since, float Last)> _known = new();
    private float? _since;

    /// <summary>Takes note that <paramref name="target" /> is the target, in sight at <paramref name="time" />.</summary>
    public void See(int target, float time)
    {
        var since = _known.TryGetValue(target, out var seen) && time - seen.Last <= Memory ? seen.Since : time;
        _known[target] = (since, time);
        _since = since;
    }

    /// <summary>True once the target last seen has been known for <paramref name="seconds" /> at <paramref name="time" />.</summary>
    public bool IsOver(float time, float seconds) => _since is { } since && time - since >= seconds;

    /// <summary>Forgets every target.</summary>
    public void Forget()
    {
        _known.Clear();
        _since = null;
    }
}
