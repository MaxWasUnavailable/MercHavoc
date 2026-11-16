using System;
using System.Collections.Generic;
using System.Linq;

namespace MercHavoc.Common.Gui;

/// <summary>
///     Lets the debug channel press IMGUI buttons. Buttons report themselves through <see cref="Draw" /> once per drawn
///     frame; a click queued with <see cref="Queue" /> makes the matching button report a press once, then is spent.
///     Nothing is recorded or pressed unless <see cref="Enabled" /> is set.
/// </summary>
public static class SyntheticClicks
{
    private const int ExpiryFrames = 10;

    private static int _frame = -1;
    private static List<DrawnButton> _drawn = [];
    private static PendingClick? _pending;

    /// <summary>Set by the plugin that offers the debug channel.</summary>
    public static bool Enabled { get; set; }

    /// <summary>
    ///     Reports a button drawn in frame <paramref name="frame" />; returns true when it is the button a queued click
    ///     targets, which is then consumed. Call once per button per frame.
    /// </summary>
    public static bool Draw(int frame, string label, bool interactable)
    {
        if (!Enabled)
            return false;

        if (frame != _frame)
        {
            _frame = frame;
            _drawn = [];
        }

        var pending = _pending;
        var occurrence = pending == null ? 0 : _drawn.Count(b => pending.Matches(b.Label));
        _drawn.Add(new DrawnButton(label, interactable));
        if (pending == null)
            return false;

        if (frame - pending.QueuedFrame > ExpiryFrames)
        {
            _pending = null;
            return false;
        }

        if (!interactable || !pending.Matches(label) || occurrence != pending.Index)
            return false;

        _pending = null;
        return true;
    }

    /// <summary>The buttons drawn in the last frame, in draw order; empty if nothing was drawn recently.</summary>
    public static IReadOnlyList<DrawnButton> Snapshot(int currentFrame) =>
        _frame >= currentFrame - 1 ? _drawn : [];

    /// <summary>
    ///     Queues a press of the <paramref name="index" />th button whose label equals <paramref name="label" />, or
    ///     starts with it when none equals it (case-insensitive), among the buttons drawn last frame.
    /// </summary>
    /// <returns>The label of the targeted button.</returns>
    /// <exception cref="InvalidOperationException">No such button, or it isn't interactable.</exception>
    public static string Queue(int currentFrame, string label, int index)
    {
        var drawn = Snapshot(currentFrame);
        var exact = drawn.Any(b => string.Equals(b.Label, label, StringComparison.OrdinalIgnoreCase));
        var pending = new PendingClick(label, exact, index, currentFrame);
        var matches = drawn.Where(b => pending.Matches(b.Label)).ToList();
        if (index < 0 || index >= matches.Count)
            throw new InvalidOperationException(matches.Count == 0
                ? $"No button '{label}' was drawn last frame."
                : $"Button '{label}' has indices 0..{matches.Count - 1}.");
        if (!matches[index].Interactable)
            throw new InvalidOperationException($"Button '{matches[index].Label}' is disabled.");

        _pending = pending;
        return matches[index].Label;
    }

    /// <summary>Clears the recorded buttons and any queued click.</summary>
    public static void Reset()
    {
        _frame = -1;
        _drawn = [];
        _pending = null;
    }

    private sealed class PendingClick(string label, bool exact, int index, int queuedFrame)
    {
        public int Index { get; } = index;
        public int QueuedFrame { get; } = queuedFrame;

        public bool Matches(string candidate) => exact
            ? string.Equals(candidate, label, StringComparison.OrdinalIgnoreCase)
            : candidate.StartsWith(label, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>A button drawn in the last frame.</summary>
public sealed class DrawnButton(string label, bool interactable)
{
    public string Label { get; } = label;
    public bool Interactable { get; } = interactable;
}
