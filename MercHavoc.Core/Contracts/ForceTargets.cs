using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>
///     The counted units of a contract's force in the field: its targets (the units of copies of
///     <see cref="ForceSpawn.Target" /> spawns), which the contract's elimination objectives count, and the units of tagged
///     spawns and groups (<see cref="ForceSpawn.Tags" />), which its destroy objectives count (<see cref="Tally" />). Units count from
///     when they are fielded, so a reinforcement adds to the total when it arrives.
/// </summary>
public sealed class ForceTargets
{
    private readonly HashSet<int> _units = [];
    private readonly Dictionary<string, HashSet<int>> _tagged = new();
    private readonly HashSet<int> _destroyed = [];
    private readonly HashSet<int> _escaped = [];
    private readonly HashSet<string> _unfieldableTags = [];
    private readonly Dictionary<string, int> _missedTagged = new();
    private int _missedTargets;
    private bool _targetsUnfieldable;

    /// <summary>The target units fielded so far, with those that failed to spawn (<see cref="Missed" />).</summary>
    public int Total => _units.Count + _missedTargets;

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
    ///     The tags of start spawns none of whose tagged units was fielded and that no reinforcement carries, so their units
    ///     can't be destroyed (<see cref="StartFielded" />), and of spawns made <see cref="Unfieldable" />.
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
        _unfieldableTags.UnionWith(spawns.SelectMany(s => s.Tags)
            .Where(tag => !_tagged.ContainsKey(tag) && !_missedTagged.ContainsKey(tag) && !later.Any(s => s.Counts(tag))));
        return GivenUp;
    }

    /// <summary>
    ///     Makes the units of <paramref name="spawn" /> unfieldable as the objectives counting them need them, such as a
    ///     convoy that can't be routed: its tags, and the targets when it is a target, so destroy objectives counting them
    ///     fail whatever is in the field.
    /// </summary>
    public void Unfieldable(ForceSpawn spawn)
    {
        foreach (var tag in spawn.Tags)
            GiveUp(tag);
        if (spawn.Target)
            GiveUp(null);
    }

    /// <summary>Makes the units of <paramref name="tag" />, or the targets for null, unfieldable, so destroy objectives counting them fail.</summary>
    public void GiveUp(string? tag)
    {
        if (tag == null)
            _targetsUnfieldable = true;
        else
            _unfieldableTags.Add(tag);
    }

    /// <summary>Counts <paramref name="units" /> (unit ids) of <paramref name="copy" /> as targets and by tag where its spawn is.</summary>
    public void Fielded(ForceCopy copy, IEnumerable<int> units)
    {
        var ids = units.ToList();
        if (copy.Spawn.Target)
            _units.UnionWith(ids);
        if (copy.Spawn.Tag is { } tag)
            Tagged(tag).UnionWith(ids);
    }

    /// <summary>Counts the unit <paramref name="unit" /> by its group's <paramref name="tag" /> (<see cref="ForceSpawn.GroupTags" />).</summary>
    public void Mark(string tag, int unit) => Tagged(tag).Add(unit);

    /// <summary>
    ///     Counts units of <paramref name="spawn" /> that failed to spawn, one for each of <paramref name="groupTags" /> (the
    ///     tag of its group, or null), as targets and by tag where they are. They can never be destroyed, so objectives that
    ///     ask for every unit never complete, but nor are the targets given up or the tag unfieldable: the contract ends only
    ///     through withdrawal or its time limit. One that needs a number of units fails once the others can't reach it.
    /// </summary>
    public void Missed(ForceSpawn spawn, IReadOnlyCollection<string?> groupTags)
    {
        if (spawn.Target)
            _missedTargets += groupTags.Count;
        foreach (var tag in groupTags.SelectMany(t => new[] { t, spawn.Tag }.OfType<string>().Distinct()))
            _missedTagged[tag] = (_missedTagged.TryGetValue(tag, out var missed) ? missed : 0) + 1;
    }

    /// <summary>Counts the unit <paramref name="unit" /> as destroyed; true when it is counted and wasn't destroyed or gone before.</summary>
    public bool Destroy(int unit) => Counted(unit) && !_escaped.Contains(unit) && _destroyed.Add(unit);

    /// <summary>Counts the unit <paramref name="unit" /> as escaped; true when it is counted and wasn't destroyed or gone before.</summary>
    public bool Escape(int unit) => Counted(unit) && !_destroyed.Contains(unit) && _escaped.Add(unit);

    /// <summary>The units an objective of <paramref name="tag" /> counts: those with the tag, or the targets for null.</summary>
    public TargetTally Tally(string? tag)
    {
        IReadOnlyCollection<int> units = tag == null ? _units : _tagged.TryGetValue(tag, out var tagged) ? tagged : [];
        var missed = tag == null ? _missedTargets : _missedTagged.TryGetValue(tag, out var count) ? count : 0;
        return new TargetTally(units.Count + missed, units.Count(_destroyed.Contains), units.Count(_escaped.Contains),
            tag == null ? _targetsUnfieldable : _unfieldableTags.Contains(tag), Missed: missed);
    }

    private HashSet<int> Tagged(string tag)
    {
        if (!_tagged.TryGetValue(tag, out var tagged))
            _tagged[tag] = tagged = [];
        return tagged;
    }

    private bool Counted(int unit) => _units.Contains(unit) || _tagged.Values.Any(t => t.Contains(unit));
}
