using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Saves;
using Application = UnityEngine.Application;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     The merc-mode switch that patches and features query. Merc mode can only be entered while the save root
///     redirect is applied, so a merc-mode session never writes the vanilla save. The redirect belongs to the
///     <see cref="FeatureName" /> feature: if the self-check disables it, the redirect is not applied and
///     <see cref="TryEnter" /> refuses. The save root only changes while no data manager is active, so a manager
///     never writes documents it loaded from one root into another.
/// </summary>
[Feature(FeatureName)]
public static class MercMode
{
    /// <summary>The self-check feature of merc mode and the patches it can't run without.</summary>
    public const string FeatureName = "Merc mode";

    private static ILogger? _logger;
    private static bool _saveRedirectApplied;

    /// <summary>The current merc-mode state.</summary>
    public static MercModeState State { get; } = new();

    /// <summary>True if merc mode can be entered at all, i.e. the save root redirect is applied.</summary>
    public static bool IsAvailable => _saveRedirectApplied;

    internal static void Initialize(ILogger logger, bool saveRedirectApplied)
    {
        _logger = logger;
        _saveRedirectApplied = saveRedirectApplied;
        DebugState.Register("merc-mode", () => State.IsActive ? $"slot {State.Slot}" : "off");
        DebugState.Register("save-root", () => State.SaveRoot ?? "vanilla");
        DebugState.Register("data-managers", () => DataManagers.AnyActive ? "loaded" : "none");
        if (!saveRedirectApplied)
            logger.Error("Save root redirect is not applied; merc mode is unavailable");
    }

    /// <summary>
    ///     Enters merc mode for the slot with id <paramref name="slotId" />, or switches to it; returns false if that
    ///     isn't possible.
    /// </summary>
    public static bool TryEnter(string slotId)
    {
        if (!_saveRedirectApplied)
        {
            _logger?.Error($"Cannot enter merc mode for slot '{slotId}': the save root redirect is not applied");
            return false;
        }

        if (!SlotId.TryParse(slotId, out var slot))
        {
            _logger?.Error($"Cannot enter merc mode: '{slotId}' is not a valid slot id (letters, digits, '-' and '_')");
            return false;
        }

        if (DataManagers.AnyActive)
        {
            _logger?.Error($"Cannot enter merc mode for slot '{slot}': game data is loaded from {State.SaveRoot ?? "the vanilla save"}");
            return false;
        }

        State.Enter(slot!, Application.persistentDataPath);
        _logger?.Info($"Merc mode active for slot '{slot}'; save root {State.SaveRoot}");
        return true;
    }

    /// <summary>Leaves merc mode, restoring the vanilla save root; returns false if that isn't possible.</summary>
    public static bool TryExit()
    {
        if (!State.IsActive)
            return true;

        if (DataManagers.AnyActive)
        {
            _logger?.Error($"Cannot leave merc mode: game data is loaded from slot '{State.Slot}'");
            return false;
        }

        _logger?.Info($"Merc mode off (was slot '{State.Slot}'); save root is vanilla again");
        State.Exit();
        return true;
    }
}
