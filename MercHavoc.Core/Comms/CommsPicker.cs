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

    /// <summary>It waited too long for the gap or the box.</summary>
    Late,

    /// <summary>No line was in the draw.</summary>
    NoLine,

    /// <summary>The mission ended for it before its line was said.</summary>
    Over
}

/// <summary>What became of a raised event, and when.</summary>
/// <param name="Time">Mission time in seconds.</param>
/// <param name="Event">The event.</param>
/// <param name="Outcome">What became of it.</param>
/// <param name="Line">The line said, or null.</param>
public sealed record CommsLogEntry(double Time, CommsEvent Event, CommsOutcome Outcome, CommsLine? Line);

/// <summary>
///     Picks what is said on the events of missions. A raised event that passes its chance waits out its own
///     <see cref="CommsEventRules.Wait" />, then the gap since the last line and a busy box, and is dropped once that takes
///     more than <see cref="CommsEventRules.StaleSeconds" />. An event that is <see cref="CommsEventRules.Always" /> said goes
///     first and doesn't wait for the gap. The line is drawn by <see cref="CommsLine.Weight" /> from the candidates not said
///     in this mission, those not said in earlier ones first. Once all of them have been said, they are in the draw again,
///     without the one said last if there are others.
/// </summary>
public sealed class CommsPicker(CommsContent content, SeededRandom random)
{
    private readonly List<Pending> _pending = [];
    private readonly List<CommsLogEntry> _log = [];

    // The texts of the lines said, the latest last.
    private readonly List<string> _said = [];
    private readonly HashSet<string> _saidThisMission = [];
    private double? _lastSpoken;

    /// <summary>The content lines are picked from. Lines said are remembered by their text, across contents.</summary>
    public CommsContent Content { get; set; } = content;

    /// <summary>What became of this mission's events.</summary>
    public IReadOnlyList<CommsLogEntry> Log => _log;

    /// <summary>Starts a mission.</summary>
    public void StartMission()
    {
        _pending.Clear();
        _log.Clear();
        _saidThisMission.Clear();
        _lastSpoken = null;
    }

    /// <summary>
    ///     Raises <paramref name="event" />, which finds <paramref name="situation" />, at mission time <paramref name="now" />;
    ///     <paramref name="certain" /> passes over its chance.
    /// </summary>
    public void Raise(CommsEvent @event, CommsSituation situation, double now, bool certain = false)
    {
        var rules = Content.Settings.Rules(@event);
        if (certain || random.Chance(rules.Chance))
            _pending.Add(new Pending(@event, situation, now + rules.Wait));
        else
            _log.Add(new CommsLogEntry(now, @event, CommsOutcome.Chance, null));
    }

    /// <summary>Drops the events whose line isn't said yet, at mission time <paramref name="now" />.</summary>
    public void Drop(double now)
    {
        _log.AddRange(_pending.Select(p => new CommsLogEntry(now, p.Event, CommsOutcome.Over, null)));
        _pending.Clear();
    }

    /// <summary>
    ///     The line to say at mission time <paramref name="now" />, or null for none, also while <paramref name="boxBusy" />.
    ///     The gap counts from when the box was last busy.
    /// </summary>
    public CommsSpoken? Update(double now, bool boxBusy)
    {
        foreach (var late in _pending.Where(p => now - p.From > Content.Settings.Rules(p.Event).StaleSeconds).ToList())
            End(late, now, Unsaid(late).Count == 0 ? CommsOutcome.NoLine : CommsOutcome.Late);
        if (boxBusy)
        {
            _lastSpoken = now;
            return null;
        }

        var gapOver = _lastSpoken is not { } last || now - last >= Content.Settings.GapSeconds;
        foreach (var pending in _pending.Where(p => now >= p.From && (gapOver || IsAlways(p))).OrderByDescending(IsAlways).ToList())
        {
            if (Pick(pending) is { } spoken)
            {
                End(pending, now, CommsOutcome.Said, spoken.Line);
                _lastSpoken = now;
                return spoken;
            }

            End(pending, now, CommsOutcome.NoLine);
        }

        return null;
    }

    private bool IsAlways(Pending pending) => Content.Settings.Rules(pending.Event).Always;

    // The candidates not said in this mission.
    private List<CommsSpoken> Unsaid(Pending pending) =>
        Content.Candidates(pending.Event, pending.Situation).Where(c => !_saidThisMission.Contains(c.Line.Text)).ToList();

    private CommsSpoken? Pick(Pending pending)
    {
        var candidates = Unsaid(pending);
        if (candidates.Count == 0)
            return null;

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
        _log.Add(new CommsLogEntry(now, pending.Event, outcome, line));
    }

    // A raised event that passed its chance, and when its line can be said.
    private sealed record Pending(CommsEvent Event, CommsSituation Situation, double From);
}
