using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The counted units of a contract's force in the field: its targets (the units of copies of
///     <see cref="ForceSpawn.Target" /> spawns), which the contract's elimination objectives count, and the units of tagged
///     spawns (<see cref="ForceSpawn.Tag" />), which its destroy objectives count (<see cref="Tally" />). Units count from
///     when they are fielded, so a reinforcement adds to the total when it arrives.
/// </summary>
public sealed class ForceTargets
{
    private readonly HashSet<int> _units = [];
    private readonly Dictionary<string, HashSet<int>> _tagged = new();
    private readonly HashSet<int> _destroyed = [];
    private readonly HashSet<int> _escaped = [];
    private readonly HashSet<string> _unfieldableTags = [];
    private bool _targetsUnfieldable;

    /// <summary>The target units fielded so far.</summary>
    public int Total => _units.Count;

    /// <summary>The target units destroyed so far.</summary>
    public int Destroyed => _units.Count(_destroyed.Contains);

    /// <summary>True once a target is fielded and every fielded target is destroyed.</summary>
    public bool Eliminated => Total > 0 && Destroyed == Total;

    /// <summary>
    ///     True when the force's start has targets but none of them was fielded (<see cref="StartFielded" />), so the
    ///     targets can't be destroyed and elimination counts the game's score instead.
    /// </summary>
    public bool GivenUp { get; private set; }

    /// <summary>
    ///     The tags of start spawns none of whose units was fielded and that no reinforcement carries, so their units can't
    ///     be destroyed (<see cref="StartFielded" />), and of spawns made <see cref="Unfieldable" />.
    /// </summary>
    public IReadOnlyCollection<string> UnfieldableTags => _unfieldableTags;

    /// <summary>
    ///     Gives the targets up if <paramref name="start" /> (the force's start spawns, now fielded) has a target but none
    ///     was fielded; true when it does. The targets, and each tag of the start's spawns, are unfieldable when none of
    ///     their units was fielded and none of <paramref name="reinforcements" /> (the force's reinforcement spawns) can
    ///     field them later.
    /// </summary>
    public bool StartFielded(IEnumerable<ForceSpawn> start, IEnumerable<ForceSpawn>? reinforcements = null)
    {
        var spawns = start.ToList();
        var later = reinforcements?.ToList() ?? [];
        GivenUp = Total == 0 && spawns.Any(s => s.Target);
        _targetsUnfieldable = GivenUp && !later.Any(s => s.Target);
        _unfieldableTags.UnionWith(spawns.Where(s => s.Tag != null).Select(s => s.Tag!)
            .Where(tag => !_tagged.ContainsKey(tag) && !later.Any(s => s.Counts(tag))));
        return GivenUp;
    }

    /// <summary>
    ///     Makes the units of <paramref name="spawn" /> unfieldable as the objectives counting them need them, such as a
    ///     convoy that can't be routed: its tag, and the targets when it is a target, so destroy objectives counting them
    ///     fail whatever is in the field.
    /// </summary>
    public void Unfieldable(ForceSpawn spawn)
    {
        if (spawn.Tag is { } tag)
            _unfieldableTags.Add(tag);
        if (spawn.Target)
            _targetsUnfieldable = true;
    }

    /// <summary>Counts <paramref name="units" /> (unit ids) of <paramref name="copy" /> as targets and by tag where its spawn is.</summary>
    public void Fielded(ForceCopy copy, IEnumerable<int> units)
    {
        var ids = units.ToList();
        if (copy.Spawn.Target)
            _units.UnionWith(ids);
        if (copy.Spawn.Tag is { } tag)
        {
            if (!_tagged.TryGetValue(tag, out var tagged))
                _tagged[tag] = tagged = [];
            tagged.UnionWith(ids);
        }
    }

    /// <summary>Counts the unit <paramref name="unit" /> as destroyed; true when it is counted and wasn't destroyed or gone before.</summary>
    public bool Destroy(int unit) => Counted(unit) && !_escaped.Contains(unit) && _destroyed.Add(unit);

    /// <summary>Counts the unit <paramref name="unit" /> as escaped; true when it is counted and wasn't destroyed or gone before.</summary>
    public bool Escape(int unit) => Counted(unit) && !_destroyed.Contains(unit) && _escaped.Add(unit);

    /// <summary>The units a destroy objective of <paramref name="tag" /> counts: those of spawns with the tag, or the targets for null.</summary>
    public TargetTally Tally(string? tag)
    {
        IReadOnlyCollection<int> units = tag == null ? _units : _tagged.TryGetValue(tag, out var tagged) ? tagged : [];
        return new TargetTally(units.Count, units.Count(_destroyed.Contains), units.Count(_escaped.Contains),
            tag == null ? _targetsUnfieldable : _unfieldableTags.Contains(tag));
    }

    private bool Counted(int unit) => _units.Contains(unit) || _tagged.Values.Any(t => t.Contains(unit));
}
