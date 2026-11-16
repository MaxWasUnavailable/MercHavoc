using System;
using System.IO;

namespace MercHavoc.Core.Saves;

/// <summary>
///     Whether merc mode is active, for which slot, and the slot's save root that replaces the vanilla save folder. The
///     vanilla save folder is never used: without an active slot there is no save root.
/// </summary>
public sealed class MercModeState
{
    private const string SavesFolder = "Saves";
    private const string ModFolder = "MercHavoc";

    /// <summary>True while a merc-mode slot is active.</summary>
    public bool IsActive => Slot != null;

    /// <summary>The active slot, or null when merc mode is off.</summary>
    public SlotId? Slot { get; private set; }

    /// <summary>The active slot's save root (<c>Saves/MercHavoc/&lt;slot&gt;</c>), or null when merc mode is off.</summary>
    public string? SaveRoot { get; private set; }

    /// <summary>The active slot's save root; throws if no slot is active, as there is no other save root to use.</summary>
    public string RequireSaveRoot() =>
        SaveRoot ?? throw new InvalidOperationException("No outfit is loaded, so there is no save root; the vanilla save is never used");

    /// <summary>The folder that holds one subfolder per slot (<c>Saves/MercHavoc</c>).</summary>
    public static string SlotsRoot(string persistentDataPath) => Path.Combine(persistentDataPath, SavesFolder, ModFolder);

    /// <summary>Activates merc mode for <paramref name="slot" /> under the game's persistent data folder.</summary>
    public void Enter(SlotId slot, string persistentDataPath)
    {
        SaveRoot = Path.Combine(SlotsRoot(persistentDataPath), slot.Value);
        Slot = slot;
    }

    /// <summary>Deactivates merc mode.</summary>
    public void Exit()
    {
        Slot = null;
        SaveRoot = null;
    }
}
