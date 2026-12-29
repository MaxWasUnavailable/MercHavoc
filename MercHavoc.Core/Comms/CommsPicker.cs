using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;

namespace MercHavoc.Core.Comms;

/// <summary>What became of a raised event.</summary>
public enum CommsOutcome
{
    /// <summary>A line was said.</summary>
    Said,

    /// <summary>Its chance failed.</summary>
    Chance,

    /// <summary>An order was answered shortly before.</summary>
    Soon,

    /// <summary>It waited too long for the box.</summary>
    Late,

    /// <summary>A newer event took its place (<see cref="CommsEvent.Overtakes" />).</summary>
    Overtaken,

    /// <summary>No line was in the draw.</summary>
    NoLine,

    /// <summary>The mission ended for it before its line was said.</summary>
    Over
}

/// <summary>What became of a raised event.</summary>
/// <param name="Raised">When it was raised, in mission seconds.</param>
/// <param name="Time">When that became of it.</param>
/// <param name="Event">The event.</param>
/// <param name="Outcome">What became of it.</param>
/// <param name="Line">The line said, or null.</param>
public sealed record CommsLogEntry(double Raised, double Time, CommsEvent Event, CommsOutcome Outcome, CommsLine? Line);

/// <summary>
///     Picks what is said on the events of missions. A raised event that passes its chance waits out its own
///     <see cref="CommsEventRules.Wait" />, then for the box. A free box takes the event of the highest
///     <see cref="CommsEventRules.Urgency" />, the oldest first. An event is dropped once it has waited for the box longer than
///     <see cref="CommsEventRules.StaleSeconds" />, or when one that overtakes it (<see cref="CommsEvent.Overtakes" />) and isn't
///     older can be said. The line is drawn by <see cref="CommsLine.Weight" /> from the candidates not said
///     in this mission, those not said in earlier ones first. Once all of them have been said, they are in the draw again,
///     without the one said last if there are others. Answers to orders have rules of their own (<see cref="CommsEvent.IsAnswer" />).
/// </summary>
public sealed class CommsPicker(CommsContent content, SeededRandom random)
{
    // In the order raised.
    private readonly List<Pending> _pending = [];
    private readonly List<CommsLogEntry> _log = [];

    // The texts of the lines said, the latest last.
    private readonly List<string> _said = [];
    private readonly HashSet<string> _saidThisMission = [];

    // When an order was last answered in this mission.
    private double _answered = double.NegativeInfinity;

    /// <summary>The content lines are picked from. Lines said are remembered by their text, across contents.</summary>
    public CommsContent Content { get; set; } = content;

    /// <summary>What became of this mission's events.</summary>
    public IReadOnlyList<CommsLogEntry> Log => _log;

    /// <summary>The events whose line isn't said yet, and when they were raised, in that order.</summary>
    public IReadOnlyList<(double Raised, CommsEvent Event)> Waiting => _pending.Select(p => (p.Raised, p.Event)).ToList();

    /// <summary>Starts a mission.</summary>
    public void StartMission()
    {
        _pending.Clear();
        _log.Clear();
        _saidThisMission.Clear();
        _answered = double.NegativeInfinity;
    }

    /// <summary>
    ///     Raises <paramref name="event" />, which finds <paramref name="situation" />, at mission time <paramref name="now" />;
    ///     <paramref name="certain" /> passes over its chance, and for an answer over the last one.
    /// </summary>
    public void Raise(CommsEvent @event, CommsSituation situation, double now, bool certain = false)
    {
        var rules = Content.Settings.Rules(@event);
        if (@event.IsAnswer)
        {
            foreach (var older in _pending.Where(p => p.Event.IsAnswer).ToList())
                End(older, now, CommsOutcome.Overtaken);
            if (!certain && now - _answered < rules.Threshold)
            {
                _log.Add(new CommsLogEntry(now, now, @event, CommsOutcome.Soon, null));
                return;
            }
        }

        if (certain || random.Chance(rules.Chance))
            _pending.Add(new Pending(@event, situation, now, now + rules.Wait));
        else
            _log.Add(new CommsLogEntry(now, now, @event, CommsOutcome.Chance, null));
    }

    /// <summary>Drops the events whose line isn't said yet, at mission time <paramref name="now" />.</summary>
    public void Drop(double now)
    {
        _log.AddRange(_pending.Select(p => new CommsLogEntry(p.Raised, now, p.Event, CommsOutcome.Over, null)));
        _pending.Clear();
    }

    /// <summary>The line to say at mission time <paramref name="now" />, or null for none, also while <paramref name="boxBusy" />.</summary>
    public CommsSpoken? Update(double now, bool boxBusy)
    {
        foreach (var late in _pending.Where(p => now - p.From > Content.Settings.Rules(p.Event).StaleSeconds).ToList())
            End(late, now, Unsaid(late).Count == 0 ? CommsOutcome.NoLine : CommsOutcome.Late);
        if (boxBusy)
            return null;

        foreach (var unspoken in _pending.Where(p => now >= p.From && Unsaid(p).Count == 0).ToList())
            End(unspoken, now, CommsOutcome.NoLine);
        var due = _pending.Where(p => now >= p.From).ToList();
        foreach (var overtaken in _pending.Where(p => due.Any(d => Overtakes(d, p))).ToList())
            End(overtaken, now, CommsOutcome.Overtaken);
        if (due.Where(_pending.Contains).OrderByDescending(Urgency).FirstOrDefault() is not { } next)
            return null;

        var spoken = Pick(next);
        End(next, now, CommsOutcome.Said, spoken.Line);
        if (next.Event.IsAnswer)
            _answered = now;
        return spoken;
    }

    private int Urgency(Pending pending) => Content.Settings.Rules(pending.Event).Urgency;

    private static bool Overtakes(Pending newer, Pending older) => newer.Event.Overtakes.Contains(older.Event) && newer.Raised >= older.Raised;

    // The candidates not said in this mission; for an answer all of them.
    private List<CommsSpoken> Unsaid(Pending pending) =>
        Content.Candidates(pending.Event, pending.Situation).Where(c => pending.Event.IsAnswer || !_saidThisMission.Contains(c.Line.Text)).ToList();

    private CommsSpoken Pick(Pending pending)
    {
        var candidates = Unsaid(pending);
        var draw = candidates.Where(c => !_said.Contains(c.Line.Text)).ToList();
        if (draw.Count == 0)
        {
            draw = candidates.Count == 1 ? candidates : candidates.OrderBy(c => _said.IndexOf(c.Line.Text)).Take(candidates.Count - 1).ToList();
            _said.RemoveAll(text => draw.Any(c => c.Line.Text == text));
        }

        var spoken = random.PickWeighted(draw, c => c.Line.Weight);
        _said.Add(spoken.Line.Text);
        _saidThisMission.Add(spoken.Line.Text);
        return spoken;
    }

    private void End(Pending pending, double now, CommsOutcome outcome, CommsLine? line = null)
    {
        _pending.Remove(pending);
        _log.Add(new CommsLogEntry(pending.Raised, now, pending.Event, outcome, line));
    }

    // A raised event that passed its chance, when it was raised and when its line can be said.
    private sealed record Pending(CommsEvent Event, CommsSituation Situation, double Raised, double From);
}
