using MercHavoc.Common.Commands;
using MercHavoc.Common.Logging;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Saves;
using Application = UnityEngine.Application;

namespace MercHavoc.Plugin.GameMode;

/// <summary>
///     The outfit session: which outfit's slot is loaded, and its save root. A session lasts from loading an outfit on
///     the title screen until the title screen loads again, through the menus and missions; the title screen has none,
///     and without a session the game has no save root at all. A session can only start while the save root redirect is
///     applied, so the game never writes the vanilla save. The redirect belongs to the <see cref="FeatureName" />
///     feature: if the self-check disables it, the redirect is not applied and <see cref="TryStart" /> refuses. The save
///     root only changes while no data manager is active, so a manager never writes documents it loaded from one root
///     into another.
/// </summary>
[Feature(FeatureName)]
public static class OutfitSession
{
    /// <summary>The self-check feature of outfit sessions and the patches they can't run without.</summary>
    public const string FeatureName = "Outfit sessions";

    private static readonly OutfitSessionState State = new();
    private static ILogger? _logger;
    private static bool _saveRedirectApplied;

    /// <summary>True while an outfit's slot is loaded: from loading an outfit until the title screen loads again.</summary>
    public static bool IsActive => State.IsActive;

    /// <summary>The loaded outfit's slot, or null without a session.</summary>
    public static SlotId? Slot => State.Slot;

    /// <summary>True if a session can start at all, i.e. the save root redirect is applied.</summary>
    public static bool IsAvailable => _saveRedirectApplied;

    internal static void Initialize(ILogger logger, bool saveRedirectApplied)
    {
        _logger = logger;
        _saveRedirectApplied = saveRedirectApplied;
        DebugState.Register("outfit-session", () => State.IsActive ? $"slot {State.Slot}" : "none");
        DebugState.Register("save-root", () => State.SaveRoot ?? "none");
        DebugState.Register("data-managers", () => DataManagers.AnyActive ? "loaded" : "none");
        if (!saveRedirectApplied)
            logger.Error("Save root redirect is not applied; no outfit can be loaded");
    }

    /// <summary>The loaded slot's save root; throws without a session, as there is no other save root to use.</summary>
    public static string RequireSaveRoot() => State.RequireSaveRoot();

    /// <summary>
    ///     Starts the session of the slot with id <paramref name="slotId" />, or switches to it; returns false if that
    ///     isn't possible.
    /// </summary>
    public static bool TryStart(string slotId)
    {
        if (!_saveRedirectApplied)
        {
            _logger?.Error($"Cannot load slot '{slotId}': the save root redirect is not applied");
            return false;
        }

        if (!SlotId.TryParse(slotId, out var slot))
        {
            _logger?.Error($"Cannot load slot '{slotId}': not a valid slot id (letters, digits, '-' and '_')");
            return false;
        }

        if (DataManagers.AnyActive)
        {
            _logger?.Error($"Cannot load slot '{slot}': game data is loaded from {State.SaveRoot ?? "no save root"}");
            return false;
        }

        State.Start(slot!, Application.persistentDataPath);
        _logger?.Info($"Outfit session started for slot '{slot}'; save root {State.SaveRoot}");
        return true;
    }

    /// <summary>Ends the session, leaving the game without a save root; returns false if that isn't possible.</summary>
    public static bool TryEnd()
    {
        if (!State.IsActive)
            return true;

        if (DataManagers.AnyActive)
        {
            _logger?.Error($"Cannot end the outfit session: game data is loaded from slot '{State.Slot}'");
            return false;
        }

        _logger?.Info($"Outfit session ended (was slot '{State.Slot}'); the game has no save root");
        State.End();
        return true;
    }
}
