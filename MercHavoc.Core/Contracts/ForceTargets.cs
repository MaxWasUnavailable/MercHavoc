using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The target units of a contract's force in the field (the units of copies of <see cref="ForceSpawn.Target" />
///     spawns), which the contract's elimination objectives count. Targets count from when they are fielded, so a target
///     reinforcement adds to the total when it arrives.
/// </summary>
public sealed class ForceTargets
{
    private readonly HashSet<int> _units = [];
    private readonly HashSet<int> _destroyed = [];

    /// <summary>The target units fielded so far.</summary>
    public int Total => _units.Count;

    /// <summary>The target units destroyed so far.</summary>
    public int Destroyed => _destroyed.Count;

    /// <summary>True once a target is fielded and every fielded target is destroyed.</summary>
    public bool Eliminated => Total > 0 && Destroyed == Total;

    /// <summary>
    ///     True when the force's start has targets but none of them was fielded (<see cref="StartFielded" />), so the
    ///     targets can't be destroyed and elimination counts the game's score instead.
    /// </summary>
    public bool GivenUp { get; private set; }

    /// <summary>
    ///     Gives the targets up if <paramref name="start" /> (the force's start spawns, now fielded) has a target but none
    ///     was fielded; true when it does.
    /// </summary>
    public bool StartFielded(IEnumerable<ForceSpawn> start)
    {
        GivenUp = Total == 0 && start.Any(s => s.Target);
        return GivenUp;
    }

    /// <summary>Counts <paramref name="units" /> (unit ids) of <paramref name="copy" /> as targets if its spawn is one.</summary>
    public void Fielded(ForceCopy copy, IEnumerable<int> units)
    {
        if (copy.Spawn.Target)
            _units.UnionWith(units);
    }

    /// <summary>Counts the unit <paramref name="unit" /> as destroyed; true when it is a target not destroyed before.</summary>
    public bool Destroy(int unit) => _units.Contains(unit) && _destroyed.Add(unit);
}
