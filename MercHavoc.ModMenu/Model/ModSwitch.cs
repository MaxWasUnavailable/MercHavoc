using System;
using MercHavoc.Common.Logging;

namespace MercHavoc.ModMenu.Model;

/// <summary>
///     A mod's switch: whether it is on, read and kept by <c>isOn</c> and <c>keep</c>, and what loads and unloads it. When either throws, the mod's
///     state is unknown: the choice is kept for the next start, and until then the switch calls neither again.
/// </summary>
internal sealed class ModSwitch(string guid, Action load, Action unload, bool inGame, Func<bool> isOn, Func<bool, string?> keep, ILogger logger)
{
    /// <summary>True if the mod is on, or will be at the next start if <see cref="NeedsRestart" />.</summary>
    public bool IsOn => isOn();

    /// <summary>True once loading or unloading has failed.</summary>
    public bool NeedsRestart { get; private set; }

    /// <summary>True if it can be switched on the title screen or <paramref name="playing" />.</summary>
    public bool CanChange(bool playing) => inGame || !playing;

    /// <summary>Switches the mod; returns why the choice can't be kept, in which case the mod stays as it is, or null.</summary>
    public string? Set(bool on)
    {
        if (on == IsOn)
            return null;
        if (keep(on) is { } problem)
            return problem;
        if (NeedsRestart)
            return null;
        try
        {
            (on ? load : unload)();
            return null;
        }
        catch (Exception e)
        {
            NeedsRestart = true;
            logger.Error($"{guid} failed to {(on ? "load" : "unload")}", e);
            return null;
        }
    }
}
