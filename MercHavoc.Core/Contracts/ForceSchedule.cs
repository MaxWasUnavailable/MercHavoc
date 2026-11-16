using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A reinforcement that fired and spawns once its delay is over.</summary>
/// <param name="Reinforcement">What spawns.</param>
/// <param name="At">Mission time in seconds when it spawns.</param>
public sealed record PendingReinforcement(ForceReinforcement Reinforcement, double At);

/// <summary>What one <see cref="ForceSchedule.Tick" /> brought.</summary>
/// <param name="Fired">The reinforcements whose trigger fired, once per firing.</param>
/// <param name="Due">The reinforcements to spawn now, once per firing whose delay is over.</param>
public sealed record ScheduleTick(IReadOnlyList<ForceReinforcement> Fired, IReadOnlyList<ForceReinforcement> Due);

/// <summary>
///     When a contract force's reinforcements spawn, fed with the mission as it goes (<see cref="Tick" />).
/// </summary>
/// <remarks>
///     <para>
///         A reinforcement fires up to <see cref="ForceReinforcement.Times" /> times in all (without end when null) and
///         spawns <see cref="ForceReinforcement.DelaySeconds" /> after each firing; each spawn fields every copy of its
///         lance (<see cref="ForceSpawn.Count" />).
///     </para>
///     <para>
///         Events fire once per occurrence: an objective completing or failing (by id once; <see cref="ForceTrigger.Required" />
///         and <see cref="ForceTrigger.Any" /> for each matching objective, several in one tick included), a lancemate lost,
///         an interval of <see cref="ForceTriggerKind.EverySeconds" /> (counted from the first tick), and the one-off moments (a time reached, an objective
///         group started, the extraction opened). Conditions (<see cref="ForceTriggerKind.NearExtraction" />,
///         <see cref="ForceTriggerKind.EnemiesAtMost" />, <see cref="ForceTriggerKind.ForceDestroyedPercent" />,
///         <see cref="ForceTriggerKind.UnitHealthBelowPercent" />) fire when they are true, also at the first tick, and
///         again only after being false in between.
///     </para>
///     <para>
///         <see cref="ForceTriggerKind.ObjectiveGroup" /> triggers above the contract's group count can never fire; they
///         are <see cref="Dropped" />.
///     </para>
/// </remarks>
public sealed class ForceSchedule
{
    private readonly List<Entry> _entries;
    private readonly List<PendingReinforcement> _pending = [];
    private MissionSnapshot? _last;

    /// <param name="reinforcements">The force's reinforcements.</param>
    /// <param name="objectiveGroups">The number of the contract's objective groups in the mission.</param>
    public ForceSchedule(IReadOnlyList<ForceReinforcement> reinforcements, int objectiveGroups)
    {
        bool Impossible(ForceReinforcement r) => r.When.Kind == ForceTriggerKind.ObjectiveGroup && r.When.Value > objectiveGroups;
        Dropped = reinforcements.Where(Impossible).ToList();
        _entries = reinforcements.Where(r => !Impossible(r)).Select(r => new Entry(r)).ToList();
    }

    /// <summary>The reinforcements left out because their trigger can never fire.</summary>
    public IReadOnlyList<ForceReinforcement> Dropped { get; }

    /// <summary>The fired reinforcements waiting for their delay.</summary>
    public IReadOnlyList<PendingReinforcement> Pending => _pending;

    /// <summary>
    ///     The reinforcements that can still fire as of the last tick: not fired their <see cref="ForceReinforcement.Times" />,
    ///     and with a trigger that can still happen. An objective trigger waits while a matching objective is unresolved.
    ///     <see cref="ForceTriggerKind.LancemateLost" /> and <see cref="ForceTriggerKind.UnitHealthBelowPercent" /> wait only while
    ///     enemies are left to cause them, the first also only while a lancemate is left. <see cref="ForceTriggerKind.EnemiesAtMost" />
    ///     and <see cref="ForceTriggerKind.ForceDestroyedPercent" /> that fired and are still true wait for other enemies to come
    ///     in, which is armed elsewhere if at all, so they don't count until their condition is false again.
    /// </summary>
    public IReadOnlyList<ForceReinforcement> Waiting => _entries.Where(e => e.CanFire(_last)).Select(e => e.Reinforcement).ToList();

    /// <summary>True while the schedule can still bring in enemies: a spawn is pending or a reinforcement is <see cref="Waiting" />.</summary>
    public bool Armed => _pending.Count > 0 || _entries.Any(e => e.CanFire(_last));

    /// <summary>Fires the reinforcements whose trigger happened since the last tick and returns them with the spawns now due.</summary>
    public ScheduleTick Tick(MissionSnapshot mission)
    {
        var fired = new List<ForceReinforcement>();
        foreach (var entry in _entries)
            for (var n = entry.Firings(_last, mission); n > 0 && entry.Remaining; n--)
            {
                entry.Fired++;
                fired.Add(entry.Reinforcement);
                _pending.Add(new PendingReinforcement(entry.Reinforcement, mission.Time + entry.Reinforcement.DelaySeconds));
            }

        _last = mission;
        var due = _pending.Where(p => p.At <= mission.Time).ToList();
        _pending.RemoveAll(due.Contains);
        return new ScheduleTick(fired, due.Select(p => p.Reinforcement).ToList());
    }

    private sealed class Entry(ForceReinforcement reinforcement)
    {
        private bool _wasTrue;
        private double? _nextInterval;

        public ForceReinforcement Reinforcement { get; } = reinforcement;
        public int Fired { get; set; }
        public bool Remaining => Reinforcement.Times == null || Fired < Reinforcement.Times;
        private ForceTrigger When => Reinforcement.When;

        // How often the trigger happened between the last tick and this one.
        public int Firings(MissionSnapshot? last, MissionSnapshot now)
        {
            switch (When.Kind)
            {
                case ForceTriggerKind.AfterSeconds:
                    return now.Time >= When.Value ? 1 : 0;
                case ForceTriggerKind.EverySeconds when When.Value <= 0:
                    return 0;
                case ForceTriggerKind.EverySeconds:
                    _nextInterval ??= now.Time + When.Value;
                    var intervals = 0;
                    for (; now.Time >= _nextInterval; _nextInterval += When.Value)
                        intervals++;
                    return intervals;
                case ForceTriggerKind.ObjectiveCompleted:
                    return Reached(last, now, ObjectiveProgress.Completed);
                case ForceTriggerKind.ObjectiveFailed:
                    return Reached(last, now, ObjectiveProgress.Failed);
                case ForceTriggerKind.ObjectiveGroup:
                    return now.Group >= When.Value ? 1 : 0;
                case ForceTriggerKind.ExtractionAvailable:
                    return now.ExtractionAvailable ? 1 : 0;
                case ForceTriggerKind.LancemateLost:
                    return Math.Max(0, now.LancematesLost - (last?.LancematesLost ?? 0));
                default:
                    var isTrue = Condition(now);
                    var rising = isTrue && !_wasTrue;
                    _wasTrue = isTrue;
                    return rising ? 1 : 0;
            }
        }

        public bool CanFire(MissionSnapshot? last)
        {
            if (!Remaining)
                return false;
            if (last == null)
                return true;
            return When.Kind switch
            {
                ForceTriggerKind.ObjectiveCompleted or ForceTriggerKind.ObjectiveFailed => last.Objectives.Any(o => Matches(o) && !o.Resolved),
                ForceTriggerKind.LancemateLost => last.LancematesAlive > 0 && last.Enemies > 0,
                ForceTriggerKind.UnitHealthBelowPercent => last.Enemies > 0,
                ForceTriggerKind.EnemiesAtMost or ForceTriggerKind.ForceDestroyedPercent => !_wasTrue,
                _ => true
            };
        }

        private bool Condition(MissionSnapshot now) => When.Kind switch
        {
            ForceTriggerKind.NearExtraction => now.ExtractionDistance <= When.Value,
            ForceTriggerKind.EnemiesAtMost => now.Enemies <= When.Value,
            ForceTriggerKind.ForceDestroyedPercent => now.ForceFielded > 0 && now.ForceDestroyed * 100.0 / now.ForceFielded >= When.Value,
            ForceTriggerKind.UnitHealthBelowPercent => now.HealthPercent < When.Value,
            _ => false
        };

        // The matching objectives that reached the state since the last tick.
        private int Reached(MissionSnapshot? last, MissionSnapshot now, ObjectiveProgress progress)
        {
            var before = last?.Objectives.ToDictionary(o => o.Id, o => o.Progress) ?? new Dictionary<string, ObjectiveProgress>();
            return now.Objectives.Count(o => Matches(o) && o.Progress == progress && (!before.TryGetValue(o.Id, out var was) || was != progress));
        }

        private bool Matches(ObjectiveStatus objective) => When.Objective switch
        {
            ForceTrigger.Any => true,
            ForceTrigger.Required => objective.Required,
            var id => objective.Id == id
        };
    }
}
