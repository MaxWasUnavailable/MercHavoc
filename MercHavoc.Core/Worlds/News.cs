using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Core.Contracts;
using MercHavoc.Core.Outfits;

namespace MercHavoc.Core.Worlds;

/// <summary>A line of the news.</summary>
/// <param name="Day">The day it is from.</param>
/// <param name="Text">What it says.</param>
public sealed record NewsLine(CalendarDate Day, string Text);

/// <summary>
///     The news of a <see cref="War" />: a line for each of its events, kept as text, so it reads the same whatever changes
///     later. The line is picked from a sequence of the war's seed and the event, so the same events give the same news
///     whenever they are told. Of the lines that fit, those the last events of that kind had are left out, up to as many as
///     are <see cref="Shown" /> beside the new one and while others are left, so none comes twice in a row.
/// </summary>
public sealed class News
{
    /// <summary>The most lines kept; the oldest go first.</summary>
    public const int Kept = 40;

    /// <summary>How many of the newest lines the strategic map shows.</summary>
    public const int Shown = 4;

    private readonly List<NewsLine> _lines;
    private readonly Dictionary<WarEventKind, IReadOnlyList<string>> _used;

    /// <summary>Restores the news from its <paramref name="lines" />, newest first, and the lines of the content <paramref name="used" /> (<see cref="Used" />).</summary>
    public News(IEnumerable<NewsLine> lines, IEnumerable<KeyValuePair<WarEventKind, IReadOnlyList<string>>> used)
    {
        _lines = lines.ToList();
        _used = used.ToDictionary(kind => kind.Key, kind => kind.Value);
    }

    /// <summary>The lines, newest first.</summary>
    public IReadOnlyList<NewsLine> Lines => _lines;

    /// <summary>The lines of the content, with their placeholders, that each kind of event has had, each once, the last one first.</summary>
    public IReadOnlyDictionary<WarEventKind, IReadOnlyList<string>> Used => _used;

    /// <summary>News without a line.</summary>
    public static News None() => new([], []);

    /// <summary>
    ///     Adds a line of <paramref name="content" /> for <paramref name="happened" />, the latest event of the war drawn from
    ///     <paramref name="seed" />. A quiet week gets none when there is news from it, and neither does an event no line fits.
    /// </summary>
    /// <param name="happened">What happened.</param>
    /// <param name="content">The lines to pick from.</param>
    /// <param name="seed">The war's seed (<see cref="War.Seed" />).</param>
    /// <param name="outfit">The outfit's name.</param>
    /// <param name="contract">The contract's name, for an event that has one.</param>
    public void Add(WarEvent happened, NewsContent content, long seed, string outfit, string? contract = null)
    {
        if (happened.Kind == WarEventKind.Quiet && _lines.Any(line => line.Day.Day > happened.Day.Day - War.DaysPerWeek))
            return;

        var fitting = content.Choices(happened, outfit, contract);
        var used = _used.TryGetValue(happened.Kind, out var lines) ? lines : [];
        var recent = used.Where(text => fitting.Any(c => c.Line.Text == text)).Take(Math.Min(Shown, fitting.Count) - 1).ToList();
        var choices = fitting.Where(c => !recent.Contains(c.Line.Text)).ToList();
        if (choices.Count == 0)
            return;

        var (line, text) = SeededRandom.From($"{seed}/news/{happened.Day.Day}/{happened.Kind}/{happened.Sector.Id}").Pick(choices);
        _used[happened.Kind] = [line.Text, .. used.Where(other => other != line.Text)];
        _lines.Insert(0, new NewsLine(happened.Day, text));
        if (_lines.Count > Kept)
            _lines.RemoveRange(Kept, _lines.Count - Kept);
    }
}
