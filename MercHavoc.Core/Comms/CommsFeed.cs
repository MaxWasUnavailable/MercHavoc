using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Comms;

/// <summary>What a <see cref="CommsFeed" /> sees of the mission at one moment.</summary>
/// <param name="Situation">The contract, its factions and who plays it; what changes in the mission is taken from <paramref name="Mission" />.</param>
/// <param name="Mission">The mission.</param>
public sealed record CommsMoment(CommsSituation Situation, MissionSnapshot Mission)
{
    /// <summary>True while the main unit is in the field and under control.</summary>
    public bool InControl { get; init; }

    /// <summary>The main unit's health, armor and shield left together; null without the unit.</summary>
    public double? Durability { get; init; }

    /// <summary>Gives the distance from the main unit to the nearest living enemy, null for none. Only called until the first contact.</summary>
    public Func<double?> NearestEnemy { get; init; } = () => null;

    /// <summary>The seconds left of the time limit; null without a running one.</summary>
    public double? SecondsLeft { get; init; }

    /// <summary>True while no line can be put in the box: there is one in it, or no box.</summary>
    public bool BoxBusy { get; init; }
}

/// <summary>
///     Turns a mission into comms events for a <see cref="CommsPicker" />. What the game tells of is noted
///     (<see cref="Note" />) and raised on the next <see cref="Tick" />; the rest is read off the moments it is fed. Nothing
///     but a failure is raised before the main unit is under control, when what was noted until then follows. A failure
///     drops the lines still waiting, its line is said whether or not the box is busy, and nothing is raised after it.
///     Once ended, nothing more is said.
/// </summary>
public sealed class CommsFeed(CommsPicker picker)
{
    // The events raised at most once a mission.
    private static readonly IReadOnlyCollection<CommsEvent> OnceOnly =
    [
        CommsEvent.Deployed, CommsEvent.FirstContact, CommsEvent.FirstKill, CommsEvent.HullLow, CommsEvent.HullCritical, CommsEvent.TimeShort,
        CommsEvent.Completed, CommsEvent.Failed
    ];

    private readonly List<(CommsEvent Event, Func<CommsSituation, CommsSituation>? About)> _noted = [];
    private readonly HashSet<CommsEvent> _raised = [];

    // The last moment under control, null before it.
    private CommsMoment? _last;
    private double _quietSince;
    private bool _stirred;
    private bool _failed;
    private bool _over;

    /// <summary>Starts a mission.</summary>
    public void StartMission()
    {
        _noted.Clear();
        _raised.Clear();
        _last = null;
        _stirred = _failed = _over = false;
        picker.StartMission();
    }

    /// <summary>Notes that <paramref name="event" /> happened; <paramref name="about" /> adds what it is about to its situation.</summary>
    public void Note(CommsEvent @event, Func<CommsSituation, CommsSituation>? about = null) => _noted.Add((@event, about));

    /// <summary>Notes that there is fighting, such as a squadmate hit.</summary>
    public void Stir() => _stirred = true;

    /// <summary>Ends the mission at mission time <paramref name="now" />, dropping what waits: the main unit is lost, or the end screen shows.</summary>
    public void End(double now)
    {
        _over = true;
        picker.Drop(now);
    }

    /// <summary>The line to say at <paramref name="now" />, over the one in the box if there is one; null for none.</summary>
    public CommsSpoken? Tick(CommsMoment now)
    {
        var time = now.Mission.Time;
        if (_over)
            return null;

        if (!_failed && _noted.Any(n => n.Event == CommsEvent.Failed))
        {
            _failed = true;
            picker.Drop(time);
            Raise(CommsEvent.Failed, now);
        }

        if (_failed)
            _noted.Clear();
        else if (now.InControl || _last != null)
            Read(now);
        return picker.Update(time, now.BoxBusy && !_failed);
    }

    /// <summary>The situation of an event raised at <paramref name="now" />.</summary>
    public static CommsSituation SituationAt(CommsMoment now) => now.Situation with
    {
        Hull = now.Mission.HealthPercent is { } hull ? (int)Math.Ceiling(hull) : null,
        Squad = now.Mission.SquadmatesAlive,
        Minutes = now.SecondsLeft is { } seconds ? (int)(seconds / 60) : null
    };

    private void Read(CommsMoment now)
    {
        var time = now.Mission.Time;
        if (_stirred || _last == null || now.BoxBusy || _noted.Count > 0 || now.Durability < _last.Durability)
            _quietSince = time;
        _stirred = false;

        Raise(CommsEvent.Deployed, now);
        foreach (var (@event, about) in _noted)
            Raise(@event, now, about);
        _noted.Clear();

        if (_last != null)
            Compare(_last, now);
        if (!_raised.Contains(CommsEvent.FirstContact) && now.NearestEnemy() <= Threshold(CommsEvent.FirstContact))
            Raise(CommsEvent.FirstContact, now);
        if (time - _quietSince >= Threshold(CommsEvent.Quiet))
        {
            _quietSince = time;
            Raise(CommsEvent.Quiet, now);
        }

        _last = now;
    }

    private void Compare(CommsMoment last, CommsMoment now)
    {
        foreach (var objective in now.Mission.Objectives)
        {
            var was = last.Mission.Objectives.FirstOrDefault(o => o.Id == objective.Id);
            if (was == null || was.Progress == objective.Progress)
                continue;
            if (objective.Progress == ObjectiveProgress.Completed)
                Raise(CommsEvent.ObjectiveDone, now, About(objective));
            else if (objective.Progress == ObjectiveProgress.Failed)
                Raise(CommsEvent.ObjectiveFailed, now, About(objective));
        }

        if (Falls(CommsEvent.HullCritical, last.Mission.HealthPercent, now.Mission.HealthPercent))
        {
            Raise(CommsEvent.HullCritical, now);
            _raised.Add(CommsEvent.HullLow);
        }
        else if (Falls(CommsEvent.HullLow, last.Mission.HealthPercent, now.Mission.HealthPercent))
            Raise(CommsEvent.HullLow, now);
        if (Falls(CommsEvent.TimeShort, last.SecondsLeft, now.SecondsLeft))
            Raise(CommsEvent.TimeShort, now);
    }

    private static Func<CommsSituation, CommsSituation> About(ObjectiveStatus objective) => situation => situation with
    {
        Objective = situation.Contract.Objectives.FirstOrDefault(o => o.Id == objective.Id)?.Label,
        Bonus = !objective.Required
    };

    // True when the value went below the event's threshold.
    private bool Falls(CommsEvent @event, double? last, double? now) => Threshold(@event) is { } threshold && last >= threshold && now < threshold;

    private double? Threshold(CommsEvent @event) => picker.Content.Settings.Rules(@event).Threshold;

    private void Raise(CommsEvent @event, CommsMoment now, Func<CommsSituation, CommsSituation>? about = null)
    {
        if (!_raised.Add(@event) && OnceOnly.Contains(@event))
            return;
        var situation = SituationAt(now);
        picker.Raise(@event, about == null ? situation : about(situation), now.Mission.Time);
    }
}
