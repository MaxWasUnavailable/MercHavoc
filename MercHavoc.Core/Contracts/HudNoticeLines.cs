using System.Collections.Generic;

namespace MercHavoc.Core.Contracts;

/// <summary>A notice line of the mission HUD, shown until a time or, held, until it is withdrawn.</summary>
public readonly record struct HudNoticeLine(string Text, double? Until);

/// <summary>
///     The notice lines of the mission HUD, oldest first: each shown for <see cref="ShowSeconds" />, or held until it is
///     withdrawn. At most <see cref="MaxLines" /> show; a line past them drops the oldest timed one, or the oldest held one
///     when every line shown is held and the new one is held too (a new timed line then drops itself).
/// </summary>
public sealed class HudNoticeLines
{
    /// <summary>Seconds a timed line shows.</summary>
    public const double ShowSeconds = 8;

    /// <summary>The most lines shown at once.</summary>
    public const int MaxLines = 3;

    private readonly List<HudNoticeLine> _lines = [];

    /// <summary>The lines shown, oldest first.</summary>
    public IReadOnlyList<HudNoticeLine> Lines => _lines;

    /// <summary>Shows <paramref name="text" /> for <see cref="ShowSeconds" /> from <paramref name="now" />.</summary>
    public void Show(string text, double now) => Add(new HudNoticeLine(text, now + ShowSeconds));

    /// <summary>Shows <paramref name="text" /> until it is withdrawn.</summary>
    public void Hold(string text) => Add(new HudNoticeLine(text, null));

    /// <summary>Takes <paramref name="text" /> down if it shows.</summary>
    public void Withdraw(string text)
    {
        for (var i = _lines.Count - 1; i >= 0; i--)
            if (_lines[i].Text == text)
                _lines.RemoveAt(i);
    }

    /// <summary>Takes down the timed lines whose time is up at <paramref name="now" />.</summary>
    public void Expire(double now)
    {
        for (var i = _lines.Count - 1; i >= 0; i--)
            if (_lines[i].Until <= now)
                _lines.RemoveAt(i);
    }

    /// <summary>Takes every line down.</summary>
    public void Clear() => _lines.Clear();

    private void Add(HudNoticeLine line)
    {
        _lines.Add(line);
        if (_lines.Count <= MaxLines)
            return;
        var oldestTimed = _lines.FindIndex(l => l.Until != null);
        _lines.RemoveAt(oldestTimed < 0 ? 0 : oldestTimed);
    }
}
