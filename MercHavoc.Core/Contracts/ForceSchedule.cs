using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Core.Contracts;

/// <summary>A reinforcement that fired and spawns once its delay is over.</summary>
/// <param name="Reinforcement">What spawns.</param>
/// <param name="At">Mission time in seconds when it spawns.</param>
/// <param name="Held">True once its time has come but the living-unit cap leaves no room for it.</param>
public sealed record PendingReinforcement(ForceReinforcement Reinforcement, double At, bool Held = false);

/// <summary>What one <see cref="ForceSchedule.Tick" /> brought.</summary>
/// <param name="Fired">The reinforcements whose trigger fired, once per firing.</param>
/// <param name="Due">The reinforcements to spawn now, once per firing whose delay is over and that fits under the living-unit cap.</param>
/// <param name="NewlyHeld">The reinforcements that became <see cref="ForceSchedule.Held" /> on this tick.</param>
public sealed record ScheduleTick(
    IReadOnlyList<ForceReinforcement> Fired,
    IReadOnlyList<ForceReinforcement> Due,
    IReadOnlyList<ForceReinforcement> NewlyHeld);

/// <summary>
///     When a contract force's reinforcements spawn, fed with the mission as it goes (<see cref="Tick" />).
/// </summary>
/// <remarks>
///     <para>
///         A reinforcement fires up to <see cref="ForceReinforcement.Times" /> times in all (without end when null) and
///         spawns <see cref="ForceReinforcement.DelaySeconds" /> after each firing; each spawn fields every copy of its
///         squad (<see cref="ForceSpawn.Count" />).
///     </para>
///     <para>
///         Events fire once per occurrence: an objective completing or failing (by id once; <see cref="ForceTrigger.Required" />
///         and <see cref="ForceTrigger.Any" /> for each matching objective, several in one tick included), an objective taken
///         (likewise, at the pick-up of its cargo and not again at the delivery), a squadmate lost, the first contact,
///         an interval of <see cref="ForceTriggerKind.EverySeconds" /> (counted from the first tick), and the one-off moments (a time reached, an objective
///         group started, the extraction opened). Conditions (<see cref="ForceTriggerKind.NearExtraction" />,
///         <see cref="ForceTriggerKind.EnemiesAtMost" />, <see cref="ForceTriggerKind.ForceDestroyedPercent" />,
///         <see cref="ForceTriggerKind.UnitHealthBelowPercent" />) fire when they are true, also at the first tick, and
///         again only after being false in between.
///     </para>
///     <para>
///         A spawn whose delay is over is held while the force's living units (<see cref="MissionSnapshot.ForceLiving" />),
///         the contract's allies (<see cref="MissionSnapshot.AlliesLiving" />) and its size together would pass the <see cref="LivingCap" />. It stays pending, so the schedule stays <see cref="Armed" />,
///         and spawns on the first tick with room for it; held spawns go in the order they were due. A reinforcement has at
///         most one held spawn: while it has one, its further occurrences are skipped and don't count against its
///         <see cref="ForceReinforcement.Times" />, and an <see cref="ForceTriggerKind.EverySeconds" /> interval counts again
///         from when the held spawn goes.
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
    private readonly LivingCap _cap;
    private readonly Func<ForceSpawn, int> _sizeOf;
    private MissionSnapshot? _last;

    /// <param name="reinforcements">The force's reinforcements.</param>
    /// <param name="objectiveGroups">The number of the contract's objective groups in the mission.</param>
    /// <param name="cap">The most force units alive at once; <see cref="LivingCap.Default" /> when null.</param>
    /// <param name="sizeOf">The units a spawn fields, all its copies together; its groups times its copies when null.</param>
    public ForceSchedule(IReadOnlyList<ForceReinforcement> reinforcements, int objectiveGroups, LivingCap? cap = null, Func<ForceSpawn, int>? sizeOf = null)
    {
        _cap = cap ?? LivingCap.Default;
        _sizeOf = sizeOf ?? (spawn => spawn.Groups.Count * spawn.Count);
        bool Impossible(ForceReinforcement r) => r.When.Kind == ForceTriggerKind.ObjectiveGroup && r.When.Value > objectiveGroups;
        Dropped = reinforcements.Where(Impossible).ToList();
        _entries = reinforcements.Where(r => !Impossible(r)).Select(r => new Entry(r)).ToList();
    }

    /// <summary>The reinforcements left out because their trigger can never fire.</summary>
    public IReadOnlyList<ForceReinforcement> Dropped { get; }

    /// <summary>The fired reinforcements waiting for their delay or, when <see cref="PendingReinforcement.Held" />, for room under the cap.</summary>
    public IReadOnlyList<PendingReinforcement> Pending => _pending;

    /// <summary>The pending reinforcements that are due but have no room under the cap.</summary>
    public IReadOnlyList<PendingReinforcement> Held => _pending.Where(p => p.Held).ToList();

    /// <summary>
    ///     The reinforcements that can still fire as of the last tick: not fired their <see cref="ForceReinforcement.Times" />,
    ///     and with a trigger that can still happen. An objective trigger waits while a matching objective is unresolved,
    ///     <see cref="ForceTriggerKind.ObjectiveTaken" /> also only while its cargo isn't picked up, and
    ///     <see cref="ForceTriggerKind.Contact" /> while a unit of the force is alive.
    ///     <see cref="ForceTriggerKind.SquadmateLost" /> and <see cref="ForceTriggerKind.UnitHealthBelowPercent" /> wait only while
    ///     enemies are left to cause them, the first also only while a squadmate is left. <see cref="ForceTriggerKind.EnemiesAtMost" />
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
            for (var n = entry.Firings(_last, mission); n > 0 && entry.Remaining && !IsHeld(entry); n--)
            {
                entry.Fired++;
                fired.Add(entry.Reinforcement);
                _pending.Add(new PendingReinforcement(entry.Reinforcement, mission.Time + entry.Reinforcement.DelaySeconds));
            }

        _last = mission;
        var (due, newlyHeld) = Release(mission);
        return new ScheduleTick(fired, due, newlyHeld);
    }

    private Entry EntryOf(ForceReinforcement reinforcement) => _entries.First(e => ReferenceEquals(e.Reinforcement, reinforcement));

    // True while a spawn of the entry is held: its further occurrences don't queue and don't use up its times.
    private bool IsHeld(Entry entry) => _pending.Any(p => p.Held && ReferenceEquals(p.Reinforcement, entry.Reinforcement));

    // Takes the pending spawns that are due and fit under the cap out of the list, in the order they were due; the first
    // that doesn't fit is held, and so are the ones after it.
    private (List<ForceReinforcement> Due, List<ForceReinforcement> NewlyHeld) Release(MissionSnapshot mission)
    {
        var due = new List<ForceReinforcement>();
        var newlyHeld = new List<ForceReinforcement>();
        var living = mission.ForceLiving;
        var blocked = false;
        foreach (var pending in _pending.Where(p => p.At <= mission.Time).OrderBy(p => p.At).ToList())
        {
            var size = _sizeOf(pending.Reinforcement.Spawn);
            if (!blocked && _cap.Admits(living, size, mission.AlliesLiving))
            {
                living += size;
                _pending.Remove(pending);
                due.Add(pending.Reinforcement);
                EntryOf(pending.Reinforcement).Restart(mission.Time);
                continue;
            }

            blocked = true;
            if (pending.Held)
                continue;
            if (_pending.Any(p => p.Held && ReferenceEquals(p.Reinforcement, pending.Reinforcement)))
            {
                _pending.Remove(pending);
                EntryOf(pending.Reinforcement).Fired--;
                continue;
            }

            _pending[_pending.IndexOf(pending)] = pending with { Held = true };
            newlyHeld.Add(pending.Reinforcement);
        }

        return (due, newlyHeld);
    }

    private sealed class Entry(ForceReinforcement reinforcement)
    {
        private bool _wasTrue;
        private double? _nextInterval;

        public ForceReinforcement Reinforcement { get; } = reinforcement;
        public int Fired { get; set; }
        public bool Remaining => Reinforcement.Times == null || Fired < Reinforcement.Times;
        private ForceTrigger When => Reinforcement.When;

        // Counts an interval trigger from <now> on, as when it fired for the first time.
        public void Restart(double now)
        {
            if (When.Kind == ForceTriggerKind.EverySeconds && When.Value > 0)
                _nextInterval = now + When.Value;
        }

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
                    return Reached(last, now, o => o.Progress == ObjectiveProgress.Completed);
                case ForceTriggerKind.ObjectiveFailed:
                    return Reached(last, now, o => o.Progress == ObjectiveProgress.Failed);
                case ForceTriggerKind.ObjectiveTaken:
                    return Reached(last, now, o => o.Taken);
                case ForceTriggerKind.Contact:
                    return now.Contact || now.ForceDestroyed > 0 ? 1 : 0;
                case ForceTriggerKind.ObjectiveGroup:
                    return now.Group >= When.Value ? 1 : 0;
                case ForceTriggerKind.ExtractionAvailable:
                    return now.ExtractionAvailable ? 1 : 0;
                case ForceTriggerKind.SquadmateLost:
                    return Math.Max(0, now.SquadmatesLost - (last?.SquadmatesLost ?? 0));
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
                ForceTriggerKind.ObjectiveTaken => last.Objectives.Any(o => Matches(o) && !o.Taken && !o.Resolved),
                ForceTriggerKind.Contact => last.ForceLiving > 0,
                ForceTriggerKind.SquadmateLost => last.SquadmatesAlive > 0 && last.Enemies > 0,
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

        // The matching objectives for which reached became true since the last tick.
        private int Reached(MissionSnapshot? last, MissionSnapshot now, Func<ObjectiveStatus, bool> reached)
        {
            var before = new HashSet<string>(last?.Objectives.Where(reached).Select(o => o.Id) ?? []);
            return now.Objectives.Count(o => Matches(o) && reached(o) && !before.Contains(o.Id));
        }

        private bool Matches(ObjectiveStatus objective) => When.Objective switch
        {
            ForceTrigger.Any => true,
            ForceTrigger.Required => objective.Required,
            var id => objective.Id == id
        };
    }
}
